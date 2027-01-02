#!/usr/bin/env python3
"""Catalogue access for the content team. Standard library only.

  atlas.py worklist OUT.json [--updates 24] [--connections 24] [--songs 24] [--skip SKIP.json]
                                              what to work on today
  atlas.py audit OUT.json                     weekly: duplicates, dead links, broken songs, countries to review
  atlas.py check DRAFTS.json                  validate drafts, send nothing
  atlas.py submit DRAFTS.json                 validate, then send to the review queue

Anything that could not run exits non-zero. It never reports an empty result instead.
"""
import argparse, collections, concurrent.futures, datetime, difflib, json, os, re, sys, time, unicodedata
import urllib.error, urllib.request
from urllib.parse import quote, unquote, urlencode, urlsplit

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


def aliases(genre):
    return [a["alias"] if isinstance(a, dict) else a for a in genre["aliases"]]


def related(genre):
    return {x["id"] for k in ("similarGenres", "subGenres", "parentGenres") for x in genre[k]}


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


def brief(g):
    return {"genreId": g["id"], "name": g["name"], "isSensitive": g["isSensitive"],
            "countries": [c["name"] for c in g["countries"]]}


def new_links(history, genres):
    """Genres that an open entry would newly link to. Links the target already has do not count."""
    out = set()
    for o in history["openRelations"]:
        target = genres.get(o["targetGenreId"])
        out |= set(o["linkedGenreIds"]) - (related(target) if target else set())
    return out


def worklist(args):
    history = call("agent/submissions", agent=True)
    genres = catalogue()
    countries = call("countries/all")
    waiting = set(history["openTargetGenreIds"])
    # Leave a genre alone for good once the agent has had an edit to it decided.
    edits = [s for s in history["submissions"] if s["kind"] == "edit"]
    done = {fold(s["name"]) for s in edits}
    rejected = {fold(s["name"]) for s in edits if s["status"] == "rejected"}
    skip = json.load(open(args.skip, encoding="utf-8")) if args.skip else {}
    skipped = {k: {fold(n) for n in v} for k, v in skip.items()}
    thin = [g for g in genres
            if len(links(g)) <= 2 and g["id"] not in waiting and fold(g["name"]) not in done
            and fold(g["name"]) not in skipped.get("updates", ())]
    thin.sort(key=lambda g: (len(links(g)), len(g.get("description") or ""), g["name"]))
    thin_today = thin[:args.updates]

    # One genre can hold only one open edit, so the three lists never share a genre.
    used = waiting | {g["id"] for g in thin_today}

    def free(kind):
        return [g for g in genres if g["id"] not in used and fold(g["name"]) not in rejected
                and fold(g["name"]) not in skipped.get(kind, ())]

    silent = sorted((g for g in free("songs") if not g["exampleSongYoutubeId"]),
                    key=lambda g: (g["isSensitive"], g["name"]))
    used |= {g["id"] for g in silent[:args.songs]}

    def gaps(g):
        return (not g["instruments"]) + (not related(g)) + (not g["parentGenres"] and not g["similarGenres"])

    linked = new_links(history, {g["id"]: g for g in genres})
    sparse = sorted((g for g in free("connections") if gaps(g) and g["id"] not in linked),
                    key=lambda g: (-gaps(g), g["name"]))
    counts = collections.Counter(c["name"] for g in genres for c in g["countries"])
    out = {
        "remainingToday": history["remainingToday"],
        "awaitingReview": len(history["openNewGenreNames"]) + len(waiting),
        "decided": [{k: s[k] for k in ("name", "kind", "status", "rejectionReason", "curatorNote")}
                    for s in history["submissions"] if s["status"] != "pending"],
        "updatesRemaining": len(thin),
        "connectionsRemaining": len(sparse),
        "songsRemaining": len(silent),
        "updates": [{
            "genreId": g["id"], "name": g["name"], "description": g.get("description"),
            "isSensitive": g["isSensitive"], "sources": links(g),
            "countries": [c["name"] for c in g["countries"]],
            "aliases": aliases(g),
        } for g in thin_today],
        "connections": [dict(brief(g), description=g.get("description"), **{
            "sources": links(g), "instruments": [i["type"] for i in g["instruments"]],
            "parents": [x["name"] for x in g["parentGenres"]], "subgenres": [x["name"] for x in g["subGenres"]],
            "similar": [x["name"] for x in g["similarGenres"]],
        }) for g in sparse[:args.connections]],
        "songs": [dict(brief(g), description=g.get("description"), aliases=aliases(g), sources=links(g))
                  for g in silent[:args.songs]],
        "genres": sorted(g["name"] for g in genres),
        "countriesByGenreCount": sorted(((c["name"], counts[c["name"]]) for c in countries), key=lambda x: (x[1], x[0])),
        "takenNames": sorted({g["name"] for g in genres}
                             | {a for g in genres for a in aliases(g)}
                             | set(history["openNewGenreNames"])
                             | {s["name"] for s in history["submissions"]}),
        "instruments": {i["type"]: i.get("description") for i in sorted(call("instruments"), key=lambda i: i["type"])},
    }
    json.dump(out, open(args.file, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(f"{len(genres)} genres; {len(thin)} still need sources, {len(sparse)} connections, "
          f"{len(silent)} a song; {out['awaitingReview']} awaiting review; "
          f"{out['remainingToday']} submissions allowed today")


def fetch_status(url):
    """(HTTP status, body). Raises when the site could not be asked, which is not the same as a dead link."""
    reason = ""
    for attempt in range(8):
        wait = 4 * (attempt + 1)
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "link-check/1.0", "Accept": "application/json"})
            with urllib.request.urlopen(req, timeout=30) as res:
                return res.status, res.read().decode(errors="replace")
        except urllib.error.HTTPError as e:
            if e.code != 429 and e.code < 500:
                return e.code, ""
            reason = f"HTTP {e.code}"
            if (e.headers.get("Retry-After") or "").isdigit():
                wait = min(60, int(e.headers["Retry-After"]) + attempt)
        except (urllib.error.URLError, TimeoutError) as e:
            reason = str(e)
        time.sleep(wait)
    raise RuntimeError(f"{urlsplit(url).netloc} could not be checked: {reason}")


def song_state(video):
    watch = quote(f"https://www.youtube.com/watch?v={video}", safe="")
    status, _ = fetch_status(f"https://www.youtube.com/oembed?format=json&url={watch}")
    return {200: "ok", 400: "gone", 404: "gone", 401: "cannot be embedded", 403: "private or blocked"}.get(
        status, f"HTTP {status}")


def english_articles(titles):
    """Maps each title to the article it ends at, or None when there is no such article."""
    out = {}
    titles = sorted(titles)
    for i in range(0, len(titles), 50):
        batch = titles[i:i + 50]
        status, body = fetch_status("https://en.wikipedia.org/w/api.php?" + urlencode(
            {"action": "query", "redirects": 1, "format": "json", "formatversion": 2, "titles": "|".join(batch)}))
        reply = json.loads(body) if status == 200 else {}
        if "query" not in reply:
            raise RuntimeError(f"en.wikipedia.org could not be checked: HTTP {status} {body[:200]}")
        q = reply["query"]
        step = {x["from"]: x["to"] for k in ("normalized", "redirects") for x in q.get(k, [])}
        missing = {p["title"] for p in q["pages"] if p.get("missing") or p.get("invalid")}
        for title in batch:
            end, hops = title, 0
            while end in step and hops < 5:
                end, hops = step[end], hops + 1
            out[title] = None if end in missing else end
    return out


def audit(args):
    genres = catalogue()
    week = datetime.date.today().isocalendar()[1] % 4
    title_of = {}
    other = []
    for g in genres:
        for u in links(g):
            parts = urlsplit(u)
            if parts.netloc == "en.wikipedia.org" and parts.path.startswith("/wiki/"):
                title_of[u] = unquote(parts.path[6:]).replace("_", " ")
            else:
                other.append({"genreId": g["id"], "name": g["name"], "url": u})
    articles = english_articles(set(title_of.values()))
    with concurrent.futures.ThreadPoolExecutor(6) as pool:
        states = list(pool.map(lambda g: song_state(g["exampleSongYoutubeId"]) if g["exampleSongYoutubeId"] else None,
                               genres))

    pairs = {}

    def pair(a, b, why):
        if a["id"] != b["id"]:
            pairs.setdefault(tuple(sorted((a["name"], b["name"]))), set()).add(why)

    names, by_article = collections.defaultdict(list), collections.defaultdict(list)
    for g in genres:
        for n in {fold(g["name"])} | {fold(a) for a in aliases(g)}:
            names[n].append(g)
        for end in {articles[title_of[u]] for u in links(g) if u in title_of} - {None}:
            # Siblings often share a country page such as "Music of Kenya"; that says nothing about duplicates.
            if not end.startswith("Music of "):
                by_article[end].append(g)
    for why, groups in (("same name or alias", names.values()), ("cite the same article", by_article.values())):
        for group in groups:
            for i, a in enumerate(group):
                for b in group[i + 1:]:
                    pair(a, b, why)
    folded = [(fold(g["name"]), {c["name"] for c in g["countries"]}, g) for g in genres]
    for i, (n, c, a) in enumerate(folded):
        for m, d, b in folded[i + 1:]:
            if c & d and difflib.SequenceMatcher(None, n, m).quick_ratio() > 0.85 \
                    and difflib.SequenceMatcher(None, n, m).ratio() > 0.85:
                pair(a, b, "similar names in one country")

    out = {
        "possibleDuplicates": [{"genres": k, "why": sorted(v)} for k, v in sorted(pairs.items())],
        "deadArticles": [dict(brief(g), url=u) for g in genres for u in links(g)
                         if u in title_of and articles[title_of[u]] is None],
        "brokenSongs": [dict(brief(g), video=g["exampleSongYoutubeId"], state=s, description=g.get("description"))
                        for g, s in zip(genres, states) if s not in (None, "ok")],
        # Each of these two lists is a quarter of the catalogue, so a month covers everything.
        "linksToOpen": other[week::4],
        "countriesToReview": [dict(brief(g), description=g.get("description"), sources=links(g),
                                   notInText=[c["name"] for c in g["countries"]
                                              if c["name"].casefold() not in (g.get("description") or "").casefold()])
                              for g in sorted(genres, key=lambda g: g["name"])[week::4]],
    }
    json.dump(out, open(args.file, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    checked = sum(s is not None for s in states)
    print(f"{len(genres)} genres, {len(title_of)} article links and {checked} songs checked; "
          + ", ".join(f"{len(v)} {k}" for k, v in out.items()))


class Resolver:
    def __init__(self, genres, history):
        self.genres = {g["id"]: g for g in genres}
        self.maps = {
            "countries": {c["name"]: c["id"] for c in call("countries/all")},
            "instruments": {i["type"]: i["id"] for i in call("instruments")},
            "genres": {g["name"]: g["id"] for g in genres},
        }
        self.relation_targets = {o["targetGenreId"] for o in history["openRelations"]} - {None}
        self.newly_linked = new_links(history, self.genres)
        self.songs = {g["exampleSongYoutubeId"]: g["name"] for g in genres if g["exampleSongYoutubeId"]}
        self.taken = {}
        for g in genres:
            self.taken[fold(g["name"])] = g["name"]
            for a in aliases(g):
                self.taken.setdefault(fold(a), g["name"])

    def ids(self, kind, names, errors):
        missing = [n for n in names if n not in self.maps[kind]]
        if missing:
            errors.append(f"unknown {kind}: {missing}")
        return [self.maps[kind][n] for n in names if n in self.maps[kind]]


def build(d, r):
    """Returns (path, payload, errors). Only a fix can take anything off a genre's lists."""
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

    song = d.get("exampleSong")
    if song:
        payload["exampleSongYoutubeId"] = song
        if not re.fullmatch(r"[A-Za-z0-9_-]{11}", song):
            errors.append("exampleSong must be the bare 11-character video id")
        elif song in r.songs:
            errors.append(f"song is already used by {r.songs[song]!r}")
    linked = set(payload["similarGenreIds"] + payload["subGenreIds"] + payload["predecessorGenreIds"])

    if d["type"] == "new":
        clash(errors, linked & r.relation_targets, r)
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
    if live["id"] in linked:
        errors.append("genre is linked to itself")
    added = linked - related(live)
    clash(errors, added & r.relation_targets, r)
    if linked and live["id"] in r.newly_linked:
        errors.append("another open entry already links to this genre; wait until it is decided")
    # Approving an edit replaces each list it carries, so send the live entries plus the additions.
    old = links(live)
    payload["sourceLinks"] = old + [u for u in sources if u not in old]
    if d["type"] == "update":
        if not {site(u) for u in payload["sourceLinks"]} - {site(u) for u in old}:
            errors.append("adds no source from a new site")
        if len(payload["sourceLinks"]) < 3:
            errors.append("leaves the genre with fewer than three sources")
    elif d["type"] == "connections":
        have = {i["id"] for i in live["instruments"]}
        if not added and not set(payload["instrumentIds"]) - have:
            errors.append("adds no genre link or instrument")
        if not d.get("evidence"):
            errors.append("no evidence")
    elif d["type"] == "song":
        if not song:
            errors.append("no song")
        if live["exampleSongYoutubeId"] and not d.get("replacesBroken"):
            errors.append("genre already has a song that is not marked broken")
    elif d["type"] == "fix":
        new_countries = set(payload["countryIds"]) - {c["id"] for c in live["countries"]}
        if not (d.get("removeCountries") or d.get("removeSources") or new_countries):
            errors.append("changes no country and removes no source")
        if not d.get("evidence"):
            errors.append("no evidence")
    else:
        return None, None, errors + [f"unknown type {d['type']!r}"]
    if d["type"] != "fix" and (d.get("removeCountries") or d.get("removeSources")):
        errors.append("only a fix may remove anything")
    if text and len(text) < len(live.get("description") or ""):
        errors.append("description is shorter than the live one")
    if len(text) > 1500:
        errors.append(f"description is {len(text)} characters, expected at most 1500")
    if payload["aliases"]:
        have = aliases(live)
        payload["aliases"] = have + [a for a in payload["aliases"] if fold(a) not in {fold(h) for h in have}]
    for key, field in (("countryIds", "countries"), ("instrumentIds", "instruments"), ("similarGenreIds", "similarGenres"),
                       ("subGenreIds", "subGenres"), ("predecessorGenreIds", "parentGenres")):
        # Countries are always sent so the reviewer sees them; other lists only when something is added.
        if payload[key] or key == "countryIds":
            payload[key] = list(dict.fromkeys([x["id"] for x in live[field]] + payload[key]))
    for field, key, current in (("removeCountries", "countryIds", {c["name"]: c["id"] for c in live["countries"]}),
                                ("removeSources", "sourceLinks", {u: u for u in old})):
        drop = d.get(field) or []
        unknown = [x for x in drop if x not in current]
        if unknown:
            errors.append(f"{field}: genre does not have {unknown}")
        gone = {current[x] for x in drop if x in current}
        payload[key] = [x for x in payload[key] if x not in gone]
        # An empty list means "no change" to the API, so the removal would silently do nothing.
        if drop and not payload[key]:
            errors.append(f"{field} would leave none")
    if live["isSensitive"]:
        payload["isSensitive"] = True
        payload["sensitiveDescription"] = d.get("sensitiveDescription") or live["sensitiveDescription"]
    return f"agent/submissions/suggest/{live['id']}", payload, errors


def clash(errors, ids, r):
    if ids:
        names = sorted(r.genres[i]["name"] for i in ids if i in r.genres)
        errors.append(f"links to a genre whose own links have an open edit: {names}")


def process(args, send):
    drafts = json.load(open(args.file, encoding="utf-8"))
    history = call("agent/submissions", agent=True)
    r = Resolver(catalogue(), history)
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
        if not errors:
            # Later drafts in this batch must not undo this one.
            ids = set(payload["similarGenreIds"] + payload["subGenreIds"] + payload["predecessorGenreIds"])
            live = r.genres.get(d.get("genreId"))
            r.newly_linked |= ids - (related(live) if live else set())
            if ids and live:
                r.relation_targets.add(live["id"])
            if d.get("exampleSong"):
                r.songs[d["exampleSong"]] = d["name"]
        results.append(result)
        print(f"{result['status']:9} {d['type']:11} {d['name']}" + (f"  {result['errors']}" if result["errors"] else ""))
    json.dump(results, open(args.file + ".results.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(dict(collections.Counter(x["status"] for x in results)))
    return 1 if any(x["status"] in ("invalid", "failed") for x in results) else 0


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("command", choices=("worklist", "check", "submit", "audit"))
    p.add_argument("file")
    p.add_argument("--updates", type=int, default=24)
    p.add_argument("--connections", type=int, default=24)
    p.add_argument("--songs", type=int, default=24)
    p.add_argument("--skip")
    args = p.parse_args()
    try:
        if args.command == "worklist":
            worklist(args)
            return 0
        if args.command == "audit":
            audit(args)
            return 0
        return process(args, send=args.command == "submit")
    except RuntimeError as e:
        print(f"COULD NOT RUN: {e}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
