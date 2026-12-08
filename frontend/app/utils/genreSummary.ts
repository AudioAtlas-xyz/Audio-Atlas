/**
 * The first sentence of a genre description, for one-line summaries in lists.
 * A sentence ends at ., ! or ? after a word of three or more letters or
 * digits (or a closing quote or bracket), followed by a space and a capital
 * letter or digit, so short abbreviations such as "c. 1920", "U.S. charts" or
 * "Dr. Dre" stay inside it. Falls back to the whole text, trimmed.
 */
export function firstSentence(text: string | null | undefined): string {
  const t = (text ?? '').trim().replace(/\s+/g, ' ')
  const m = t.match(/^.+?(?:[A-Za-z0-9]{3}|[)"'”’])[.!?](?=\s+["“'‘(]?[A-Z0-9])/)
  return m ? m[0] : t
}
