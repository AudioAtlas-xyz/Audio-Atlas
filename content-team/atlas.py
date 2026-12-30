#!/usr/bin/env python3
"""Catalogue access for the content team. Standard library only.

  atlas.py worklist OUT.json [--updates 24]   what to work on today
  atlas.py check DRAFTS.json                  validate drafts, send nothing
  atlas.py submit DRAFTS.json                 validate, then send to the review queue

Anything that could not run exits non-zero. It never reports an empty result instead.
"""
import argparse, collections, concurrent.futures, json, os, re, sys, time, unicodedata
import urllib.error, urllib.request
from urllib.parse import urlsplit

API = os.environ.get("ATLAS_API", "https://api-audioatlas.azurewebsites.net/api")
# When the key is saved as a network secret the proxy fills it in, so a placeholder is sent.
KEY = os.environ.get("AUDIOATLAS_AGENT_KEY") or "supplied-by-network-secret"
AVOID = re.compile(r"\b(tribal|primitive|primal|ethnic music|world music|exotic|mysterious|discovered by)\b", re.I)


def call(path, body=None, agent=False):
    headers = {"Accept": "application/json"}
    if agent:
        headers["Authorization"] = f"Bearer {KEY}"
    data = None
    if body is not None:
        data = json.dumps(body).encode()
        headers["Content-Type"] = "application/json"
    for attempt in range(4):
        try:
            req = urllib.request.Request(f"{API}/{path}", data=data, headers=headers)
            with urllib.request.urlopen(req, timeout=60) as res:
                return json.load(res)
        except urllib.error.HTTPError as e:
            detail = e.read().decode(errors="replace")[:500]
            # A POST is not retried: the first one may have been saved.
            if e.code < 500 or data or attempt == 3:
                raise RuntimeError(f"{path}: HTTP {e.code} {detail}") from None
        except (urllib.error.URLError, TimeoutError) as e:
            if data or attempt == 3:
                raise RuntimeError(f"{path}: {e}") from None
        time.sleep(5 * (attempt + 1))


def fold(name):
    s = unicodedata.normalize("NFKD", name).casefold()
    return "".join(c for c in s if c.isalnum())


def links(genre):
    return [s["sourceLink"] for s in genre.get("sources") or []]


def site(url):
    host = urlsplit(url).netloc.lower().removeprefix("www.")
    return "wikipedia" if host.endswith("wikipedia.org") else host


def catalogue():
    listing = call("genres")
    if not listing:
        raise RuntimeError("The catalogue came back empty; refusing to continue.")
    with concurrent.futures.ThreadPoolExecutor(8) as pool:
        return list(pool.map(lambda g: call(f"genres/{g['id']}"), listing))


def worklist(args):
    history = call("agent/submissions", agent=True)
    genres = catalogue()
    countries = call("countries/all")
    waiting = set(history["openTargetGenreIds"])
    # Leave a genre alone for good once the agent has had an edit to it decided.
    done = {fold(s["name"]) for s in history["submissions"] if s["kind"] == "edit"}
    thin = [g for g in genres
            if len(links(g)) <= 2 and g["id"] not in waiting and fold(g["name"]) not in done]
    thin.sort(key=lambda g: (len(links(g)), len(g.get("description") or ""), g["name"]))
    counts = collections.Counter(c["name"] for g in genres for c in g["countries"])
    out = {
        "remainingToday": history["remainingToday"],
        "awaitingReview": len(history["openNewGenreNames"]) + len(waiting),
        "decided": [{k: s[k] for k in ("name", "kind", "status", "rejectionReason", "curatorNote")}
                    for s in history["submissions"] if s["status"] != "pending"],
        "updatesRemaining": len(thin),
        "updates": [{
            "genreId": g["id"], "name": g["name"], "description": g.get("description"),
            "isSensitive": g["isSensitive"], "sources": links(g),
            "countries": [c["name"] for c in g["countries"]],
            "aliases": [a["alias"] if isinstance(a, dict) else a for a in g["aliases"]],
        } for g in thin[:args.updates]],
        "countriesByGenreCount": sorted(((c["name"], counts[c["name"]]) for c in countries), key=lambda x: (x[1], x[0])),
        "takenNames": sorted({g["name"] for g in genres}
                             | {a["alias"] if isinstance(a, dict) else a for g in genres for a in g["aliases"]}
                             | set(history["openNewGenreNames"])
                             | {s["name"] for s in history["submissions"]}),
        "instruments": sorted(i["type"] for i in call("instruments")),
    }
    json.dump(out, open(args.file, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(f"{len(genres)} genres; {len(thin)} still need sources; {out['awaitingReview']} awaiting review; "
          f"{out['remainingToday']} submissions allowed today")


class Resolver:
    def __init__(self, genres):
        self.genres = {g["id"]: g for g in genres}
        self.maps = {
            "countries": {c["name"]: c["id"] for c in call("countries/all")},
            "instruments": {i["type"]: i["id"] for i in call("instruments")},
            "genres": {g["name"]: g["id"] for g in genres},
        }
        self.taken = {}
        for g in genres:
            self.taken[fold(g["name"])] = g["name"]
            for a in g["aliases"]:
                self.taken.setdefault(fold(a["alias"] if isinstance(a, dict) else a), g["name"])

    def ids(self, kind, names, errors):
        missing = [n for n in names if n not in self.maps[kind]]
        if missing:
            errors.append(f"unknown {kind}: {missing}")
        return [self.maps[kind][n] for n in names if n in self.maps[kind]]


def build(d, r):
    """Returns (path, payload, errors). Updates only ever add to a genre's lists."""
    errors = []
    text = (d.get("description") or "").strip()
    sources = d.get("sources") or []
    if (d.get("check") or {}).get("verdict") != "pass":
        errors.append("not passed by the checker")
    if any(urlsplit(u).scheme not in ("http", "https") for u in sources):
        errors.append("a source is not a web link")
    if text and AVOID.search(text):
        errors.append(f"wording to avoid: {AVOID.search(text).group(0)!r}")
    if d.get("isSensitive") and not (d.get("sensitiveDescription") or "").strip():
        errors.append("sensitive without a sensitivity notice")

    payload = {
        "description": text or None,
        "isSensitive": bool(d.get("isSensitive")),
        "sensitiveDescription": d.get("sensitiveDescription"),
        "startDate": f"{d['startYear']:04d}-01-01" if d.get("startYear") else None,
        "aliases": d.get("aliases") or [],
        "sourceLinks": list(sources),
        "countryIds": r.ids("countries", d.get("countries") or [], errors),
        "instrumentIds": r.ids("instruments", d.get("instruments") or [], errors),
        "similarGenreIds": r.ids("genres", d.get("similar") or [], errors),
        "subGenreIds": r.ids("genres", d.get("subgenres") or [], errors),
        "predecessorGenreIds": r.ids("genres", d.get("parents") or [], errors),
    }

    if d["type"] == "new":
        if fold(d["name"]) in r.taken:
            errors.append(f"already in the catalogue as {r.taken[fold(d['name'])]!r}")
        for a in payload["aliases"]:
            if fold(a) in r.taken:
                errors.append(f"alias {a!r} is already {r.taken[fold(a)]!r}")
        if not payload["countryIds"]:
            errors.append("no country")
        if len({site(u) for u in sources}) < 2:
            errors.append("needs sources from at least two different sites")
        if not 300 <= len(text) <= 1500:
            errors.append(f"description is {len(text)} characters, expected 300 to 1500")
        payload["newGenreName"] = d["name"]
        return "agent/submissions", payload, errors

    live = r.genres.get(d.get("genreId"))
    if live is None:
        return None, None, errors + ["genre is not in the live catalogue"]
    if live["name"] != d["name"]:
        errors.append(f"id belongs to {live['name']!r}")
    # Approving an edit replaces each list it carries, so send the live entries plus the additions.
    old = links(live)
    payload["sourceLinks"] = old + [u for u in sources if u not in old]
    if not {site(u) for u in payload["sourceLinks"]} - {site(u) for u in old}:
        errors.append("adds no source from a new site")
    if len(payload["sourceLinks"]) < 3:
        errors.append("leaves the genre with fewer than three sources")
    if text and len(text) < len(live.get("description") or ""):
        errors.append("description is shorter than the live one")
    if len(text) > 1500:
        errors.append(f"description is {len(text)} characters, expected at most 1500")
    if payload["aliases"]:
        have = [a["alias"] if isinstance(a, dict) else a for a in live["aliases"]]
        payload["aliases"] = have + [a for a in payload["aliases"] if fold(a) not in {fold(h) for h in have}]
    for key, field in (("countryIds", "countries"), ("instrumentIds", "instruments"), ("similarGenreIds", "similarGenres"),
                       ("subGenreIds", "subGenres"), ("predecessorGenreIds", "parentGenres")):
        # Countries are always sent so the reviewer sees them; other lists only when something is added.
        if payload[key] or key == "countryIds":
            payload[key] = list(dict.fromkeys([x["id"] for x in live[field]] + payload[key]))
    if live["isSensitive"]:
        payload["isSensitive"] = True
        payload["sensitiveDescription"] = d.get("sensitiveDescription") or live["sensitiveDescription"]
    return f"agent/submissions/suggest/{live['id']}", payload, errors


def process(args, send):
    drafts = json.load(open(args.file, encoding="utf-8"))
    r = Resolver(catalogue())
    seen, results = set(), []
    for d in drafts:
        path, payload, errors = build(d, r)
        key = d.get("genreId") or fold(d["name"])
        if key in seen:
            errors.append("appears twice in this batch")
        seen.add(key)
        result = {"name": d["name"], "type": d["type"], "status": "invalid" if errors else "valid", "errors": errors}
        if send and not errors:
            try:
                result.update(status="submitted", id=call(path, payload, agent=True)["id"])
            except RuntimeError as e:
                result.update(status="failed", errors=[str(e)])
        results.append(result)
        print(f"{result['status']:9} {d['type']:6} {d['name']}" + (f"  {result['errors']}" if result["errors"] else ""))
    json.dump(results, open(args.file + ".results.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(dict(collections.Counter(x["status"] for x in results)))
    return 1 if any(x["status"] in ("invalid", "failed") for x in results) else 0


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("command", choices=("worklist", "check", "submit"))
    p.add_argument("file")
    p.add_argument("--updates", type=int, default=24)
    args = p.parse_args()
    try:
        if args.command == "worklist":
            worklist(args)
            return 0
        return process(args, send=args.command == "submit")
    except RuntimeError as e:
        print(f"COULD NOT RUN: {e}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
