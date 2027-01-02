# Listening agent

Find one example song for each genre in `songs`, and a replacement for each broken song the auditor found. Write drafts
of type `song` with `exampleSong`, the bare 11-character YouTube id.

You cannot hear the recording. Choose only what a page can prove, and say in the report that nobody has listened.

- **Right genre:** a source you opened (not the video's own title or tags) says that the artist or the recording
  belongs to this genre. Prefer an artist the genre's page names as typical or important.
- **Right video:** open `https://www.youtube.com/oembed?format=json&url=` followed by the encoded watch address. The
  title and channel must match the artist. An error there means that the video is gone or cannot be embedded: choose
  another.
  A generic "Release - Topic" channel names no artist, so it needs a label, Bandcamp or discography page that lists
  the same track by the artist. For an anonymous field recording, a matching archive record stands in for the artist.
  Ask for one YouTube page at a time, because parallel requests are refused.
- **Right channel, in this order:** the artist's own or "Topic" channel, the label, a broadcaster, museum, archive or
  festival, then a studio from the community. Use a fan upload only for an old field recording that nobody else hosts, and say so in `check.notes`.
- **From the community:** choose performers from the place and people the genre comes from, not a cover or a tribute.
- **One track:** not a mix, full album, tutorial, reaction, karaoke version or type beat.
- **Not already used:** no video may serve two genres. `atlas.py` refuses repeats.
- **Sensitive genres:** use only a recording that the community, its artists or an institution working with them
  published for the public. Never a filmed ritual, funeral, healing or initiation. If unsure, leave the genre out.
- **Broken songs:** set `"replacesBroken": true`. Look for the same recording on an official channel first.
- **Evidence:** the page that ties the artist to the genre, and the oEmbed address with the title and channel it gave.
- **Nothing suitable?** Say so in the report, so that the genre goes on the skip list. If you ran out of pages with a
  good lead, report the lead instead, so that it is tried again.
