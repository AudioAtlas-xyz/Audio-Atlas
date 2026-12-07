/**
 * URL slugs for genre pages (/genre/<slug>) and country pages (/country/<slug>).
 *
 * The slug is derived from the genre's name alone, so any component that has
 * a genre's name can link to its page without another request. Genre names
 * are unique in the catalogue; `buildGenreSlugIndex` reports any two names that
 * would still share a slug.
 *
 * Kept free of Nuxt imports: nuxt.config.ts and the server route import it too.
 */

/** Letters that Unicode normalisation does not reduce to ASCII. */
const SPECIAL_LETTERS: Record<string, string> = {
  ß: 'ss', æ: 'ae', œ: 'oe', ø: 'o', ð: 'd', đ: 'd', þ: 'th',
  ħ: 'h', ł: 'l', ı: 'i', ŋ: 'ng'
}

/** "Merengue Caraqueño" -> "merengue-caraqueno", "'Ōte'a" -> "otea", "Għana" -> "ghana". */
export function genreSlug(name: string): string {
  return name
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[ßæœøðđþħłıŋ]/g, c => SPECIAL_LETTERS[c] ?? c)
    .replace(/&/g, ' and ')
    // Apostrophes and okinas join a word rather than split it.
    .replace(/['’‘ʻʼ`]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}

/** Site-relative path of a genre's page. */
export function genrePath(genre: { name: string }): string {
  return `/genre/${genreSlug(genre.name)}`
}

/** Site-relative path of a country's page. Same slug rules as genres. */
export function countryPath(country: { name: string }): string {
  return `/country/${genreSlug(country.name)}`
}

export interface GenreSlugEntry {
  id: string
  slug: string
}

/**
 * Slug-to-id index for the genre catalogue (and, with the same rules, the
 * country list). When two names reduce to the same
 * slug, the genre listed first keeps it and the collision is reported so the
 * build log shows it; the other genre is still reachable by its old
 * `/genres?genreId=` URL.
 */
export function buildGenreSlugIndex(genres: Array<{ id: string, name: string }>): {
  entries: GenreSlugEntry[]
  collisions: Array<{ slug: string, names: string[] }>
} {
  const bySlug = new Map<string, Array<{ id: string, name: string }>>()
  for (const g of genres) {
    const slug = genreSlug(g.name)
    if (!slug) continue
    const list = bySlug.get(slug) ?? []
    list.push(g)
    bySlug.set(slug, list)
  }
  const entries: GenreSlugEntry[] = []
  const collisions: Array<{ slug: string, names: string[] }> = []
  for (const [slug, list] of bySlug) {
    entries.push({ id: list[0]!.id, slug })
    if (list.length > 1) collisions.push({ slug, names: list.map(g => g.name) })
  }
  return { entries, collisions }
}
