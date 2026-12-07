import { useApi } from '#imports'
import { genreSlug } from '~/utils/genreSlug'
import type { GenreSlugEntry } from '~/utils/genreSlug'

// One copy per process: the browser tab, or the whole prerender run.
let index: Promise<GenreSlugEntry[]> | null = null

/**
 * Resolves the slug in a /genre/<slug> URL to the genre's id.
 *
 * Reads the build-time index first. A genre added or renamed since the last
 * build is not in it, so a miss falls back to the live catalogue. Returns
 * null only when neither knows the slug; a failed request throws.
 */
export function useGenreSlugs() {
  const { api } = useApi()

  const loadIndex = () => {
    index ??= $fetch<GenreSlugEntry[]>('/genre-slugs.json').catch((err) => {
      index = null
      throw err
    })
    return index
  }

  async function resolveGenreId(slug: string): Promise<string | null> {
    const hit = (await loadIndex().catch(() => [])).find(e => e.slug === slug)
    if (hit) return hit.id
    const live = await api<Array<{ id: string, name: string }>>('/genres')
    return live.find(g => genreSlug(g.name) === slug)?.id ?? null
  }

  return { resolveGenreId }
}
