import { useApi } from '#imports'
import { genreSlug } from '~/utils/genreSlug'
import type { GenreSlugEntry } from '~/utils/genreSlug'

// One copy per process: the browser tab, or the whole prerender run.
const indexes = new Map<string, Promise<GenreSlugEntry[]>>()

function loadIndex(file: string) {
  let index = indexes.get(file)
  if (!index) {
    index = $fetch<GenreSlugEntry[]>(file).catch((err) => {
      indexes.delete(file)
      throw err
    })
    indexes.set(file, index)
  }
  return index
}

/**
 * Resolves the slug in a /genre/<slug> or /country/<slug> URL to the id the
 * API needs.
 *
 * Reads the build-time index first. An entry added or renamed since the last
 * build is not in it, so a miss falls back to the live list. Returns null only
 * when neither knows the slug; a failed request throws.
 */
export function useSlugResolver() {
  const { api } = useApi()

  async function resolve(file: string, liveList: string, slug: string): Promise<string | null> {
    const hit = (await loadIndex(file).catch(() => [])).find(e => e.slug === slug)
    if (hit) return hit.id
    const live = await api<Array<{ id: string, name: string }>>(liveList)
    return live.find(item => genreSlug(item.name) === slug)?.id ?? null
  }

  /** Slug of an id, from the build-time index only (for forwarding old URLs). */
  async function slugForId(file: string, id: string): Promise<string | null> {
    return (await loadIndex(file).catch(() => [])).find(e => e.id === id)?.slug ?? null
  }

  return {
    resolveGenreId: (slug: string) => resolve('/genre-slugs.json', '/genres', slug),
    resolveCountryId: (slug: string) => resolve('/country-slugs.json', '/countries/all', slug),
    genreSlugForId: (id: string) => slugForId('/genre-slugs.json', id),
    countrySlugForId: (id: string) => slugForId('/country-slugs.json', id)
  }
}
