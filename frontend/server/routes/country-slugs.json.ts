import { createError, defineEventHandler } from 'h3'
import { buildGenreSlugIndex } from '../../app/utils/genreSlug'

/**
 * Slug-to-id index for /country/<slug> pages, prerendered to a static
 * /country-slugs.json at build time. Same pattern as /genre-slugs.json.
 */
let cached: Promise<ReturnType<typeof buildGenreSlugIndex>['entries']> | null = null

export default defineEventHandler(() => {
  cached ??= (async () => {
    const config = useRuntimeConfig()
    const url = `${config.public.backendBaseUrl}/api/countries/all`
    const countries = await $fetch<Array<{ id: string, name: string }>>(url, { retry: 3, retryDelay: 1000 })
    return buildGenreSlugIndex(countries).entries
  })()

  return cached.catch((err: unknown) => {
    cached = null
    // A failure must not look like an empty country list.
    throw createError({ statusCode: 502, statusMessage: `Could not load the country list: ${err instanceof Error ? err.message : String(err)}` })
  })
})
