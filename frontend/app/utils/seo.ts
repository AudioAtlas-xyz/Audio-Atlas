/**
 * Helpers for page-level SEO on content pages (genre, country, browse).
 *
 * Kept free of Nuxt imports so they can be unit-tested directly.
 */

/** Public origin used for absolute URLs in canonical tags and JSON-LD. */
export const SITE_URL = 'https://audioatlas.xyz'

/**
 * A genre page with less descriptive text than this is treated as thin content
 * and served with `noindex, follow`: still reachable and still passing links,
 * but kept out of search results until a contributor enriches it. Thin pages
 * in bulk can drag down how search engines rate the whole domain.
 */
export const MIN_INDEXABLE_DESCRIPTION_LENGTH = 200

/** Meta descriptions are cut at roughly this length in search results. */
const META_DESCRIPTION_MAX = 160

/**
 * Collapse whitespace and trim `text` to a meta-description length, breaking at
 * a word boundary and adding an ellipsis when it had to cut.
 */
export function toMetaDescription(text: string | null | undefined, max = META_DESCRIPTION_MAX): string {
  const clean = (text ?? '').replace(/\s+/g, ' ').trim()
  if (clean.length <= max) return clean
  const cut = clean.slice(0, max - 1)
  const lastSpace = cut.lastIndexOf(' ')
  const base = lastSpace > max * 0.6 ? cut.slice(0, lastSpace) : cut
  return `${base.replace(/[\s,;:.–—-]+$/, '')}…`
}

/** Whether a description is substantial enough for the page to be indexed. */
export function hasIndexableDescription(text: string | null | undefined): boolean {
  return (text ?? '').replace(/\s+/g, ' ').trim().length >= MIN_INDEXABLE_DESCRIPTION_LENGTH
}

/**
 * Join names as natural English ("A, B and C"), listing at most `max` and
 * summarising the rest ("A, B, C and 12 more").
 */
export function listNames(names: string[], max = 3): string {
  const unique = [...new Set(names.filter(Boolean))]
  if (unique.length === 0) return ''
  if (unique.length === 1) return unique.join('')
  if (unique.length <= max) return `${unique.slice(0, -1).join(', ')} and ${unique.slice(-1).join('')}`
  return `${unique.slice(0, max).join(', ')} and ${unique.length - max} more`
}

/** Source links that identify the same entity elsewhere, for schema.org `sameAs`. */
export function sameAsLinks(links: string[]): string[] {
  return links.filter((link) => {
    try {
      const { protocol, hostname } = new URL(link)
      const host = hostname.toLowerCase()
      return protocol === 'https:' && ['wikipedia.org', 'wikidata.org'].some(d => host === d || host.endsWith(`.${d}`))
    } catch {
      return false
    }
  })
}
