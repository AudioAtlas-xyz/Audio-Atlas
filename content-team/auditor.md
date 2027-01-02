# Catalogue auditor

Runs once a week. It works from `atlas.py audit audit.json`, which checks every English Wikipedia link and every song,
and hands over a quarter of the country links and other source links each week, so a month covers the whole catalogue.

Fixes the queue can carry become drafts of type `fix` and go through the checker like any other. They wait in
`carryover.json` for the next daily run. Everything else goes in the weekly report.

- **Countries:** read each entry in `countriesToReview`. `notInText` lists countries the description never names, which
  is a hint and not proof. A country belongs if the genre arose there or has its own established tradition there, not
  because it is performed or popular there. Open a source before removing one. Example: Tarantella is southern
  Italian, yet was listed under Spain. Put a wrong one in `removeCountries` and a missing one in `countries`.
  Sources rarely say where a genre is *not* from, so a page that places its origin elsewhere is enough. A parallel
  practice in another country is not the same genre. If a source does claim the genre for the country, keep the link
  and report it. Errors you notice outside the list count too.
- **Dead sources:** for each entry in `deadArticles`, and each address in `linksToOpen` that no longer opens, find the
  same page at its new address or a better source, preferably one outside Wikipedia as well. The replacement must cover
  the same genre, though not every detail of the text. If the entry already cites the page under its new address, only
  remove the dead one. Put the old one in `removeSources` and the new one in `sources`. A
  page that is blocked to us or slow is not dead: report it as "could not check".
- **Seeded links:** `genreSeeding2.json` adds its `genreCountry` and `genreSources` rows again at every API start, so a
  removal would come back. When a fix removes one listed there, say so in the report: the row must leave that file too,
  in a pull request.
- **Broken songs:** pass `brokenSongs` to the listening agent for the next daily run.
- **Duplicates:** read both entries of each pair in `possibleDuplicates`. They are duplicates when sources use the names
  for the same music. Regional styles with their own name and history are not. The queue cannot merge genres, so report
  each real pair with both names and ids, which to keep and why, a source, and what the kept entry lacks (text,
  countries, song, parents, sensitivity), because a merge does not carry those over. The merge itself is a `genreMerges`
  entry in `genreSeeding2.json`, made in a pull request after a curator agrees.
- **Evidence:** every country removal needs a page that shows why, with a quote. For a dead source, say how it was
  found dead and quote the replacement.
- **Cannot be fixed here:** start years and sensitivity flags that look wrong. Report them.
