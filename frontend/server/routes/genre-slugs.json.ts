import { createError, defineEventHandler } from 'h3'
import { buildGenreSlugIndex } from '../../app/utils/genreSlug'

/**
 * Slug-to-id index for /genre/<slug> pages, prerendered to a static
 * /genre-slugs.json at build time (the site has no server at runtime).
 *
 * Genre pages read it to turn the slug in their URL into the id the API needs.
 * A genre created after the last build is missing from it; the page falls back
 * to the live catalogue for those.
 */
let cached: Promise<ReturnType<typeof buildGenreSlugIndex>['entries']> | null = null

export default defineEventHandler(() => {
  cached ??= (async () => {
    const config = useRuntimeConfig()
    const url = `${config.public.backendBaseUrl}/api/genres`
    const genres = await $fetch<Array<{ id: string, name: string }>>(url, { retry: 3, retryDelay: 1000 })
    return buildGenreSlugIndex(genres).entries
  })()

  return cached.catch((err: unknown) => {
    cached = null
    // A failure must not look like an empty catalogue.
    throw createError({ statusCode: 502, statusMessage: `Could not load the genre list: ${err instanceof Error ? err.message : String(err)}` })
  })
})
