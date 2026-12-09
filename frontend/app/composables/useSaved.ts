import { computed } from 'vue'
import type { MergeSavedResult, SavedGenre } from '~/types/saved'
import {
  addSave,
  readBrowserSaves,
  removeSave,
  SAVED_STORAGE_KEY,
  writeBrowserSaves,
  type SavedEntry
} from '~/utils/savedGenres'

type Where = 'browser' | 'account'

/** What the toast after a save or removal says. */
export interface SavedToast {
  genre: { id: string, name: string }
  kind: 'saved' | 'removed' | 'failed'
  where: Where
  /** Changes on every toast so the same genre twice still restarts the timer. */
  at: number
}

/** Shown once after sign-in, when saves made in the browser moved into the account. */
export interface SavedMoved {
  moved: number
  hadBefore: number
  total: number
}

const browserStorage = () => {
  try {
    return typeof window !== 'undefined' ? window.localStorage : null
  } catch {
    return null
  }
}

/**
 * Genres saved to come back to ("Saved").
 *
 * Signed out, saves live in this browser and survive closing it. Signed in,
 * they live in the account (/api/saved-genres). When someone signs in with
 * saves in the browser, `sync` moves them into the account, never removing
 * anything already there, then clears the browser copy and sets `moved` so the
 * layout can say so.
 */
export const useSaved = () => {
  const entries = useState<SavedEntry[]>('saved-entries', () => [])
  const where = useState<Where>('saved-where', () => 'browser')
  const ready = useState<boolean>('saved-ready', () => false)
  const toast = useState<SavedToast | null>('saved-toast', () => null)
  const moved = useState<SavedMoved | null>('saved-moved', () => null)
  const syncedFor = useState<string | null>('saved-synced-for', () => null)

  const ids = computed(() => new Set(entries.value.map(e => e.id)))
  const count = computed(() => entries.value.length)
  const isSaved = (id: string) => ids.value.has(id)

  const { api } = useApi()

  const toEntry = (g: SavedGenre): SavedEntry => ({ id: g.id, name: g.name, savedAt: g.savedAt ?? new Date().toISOString() })

  /** Loads the list for whoever is signed in now. Safe to call repeatedly. */
  const sync = async (userId: string | null) => {
    if (typeof window === 'undefined') return
    const key = userId ?? 'browser'
    // The layout calls this both when fetchUser settles and when the user
    // changes; the second call for the same person must not merge twice.
    if (syncedFor.value === key) return
    syncedFor.value = key
    ready.value = false

    if (!userId) {
      where.value = 'browser'
      entries.value = readBrowserSaves(browserStorage())
      ready.value = true
      return
    }

    where.value = 'account'
    const browserSaves = readBrowserSaves(browserStorage())
    if (browserSaves.length) {
      try {
        const result = await api<MergeSavedResult>('/saved-genres/merge', {
          method: 'POST',
          body: { saves: browserSaves.map(s => ({ genreId: s.id, savedAt: s.savedAt })) }
        })
        writeBrowserSaves(browserStorage(), [])
        const movedCount = result.added + result.alreadySaved
        if (movedCount > 0) moved.value = { moved: movedCount, hadBefore: result.total - result.added, total: result.total }
      } catch (err) {
        // Keep the browser copy so the next sign-in tries again. Nothing is lost.
        console.error('[saved] could not move browser saves into the account:', err)
      }
    }

    try {
      const list = await api<SavedGenre[]>('/saved-genres')
      entries.value = list.map(toEntry)
    } catch (err) {
      console.error('[saved] could not load saved genres:', err)
      entries.value = []
    }
    ready.value = true
  }

  const show = (genre: { id: string, name: string }, kind: SavedToast['kind']) => {
    toast.value = { genre: { id: genre.id, name: genre.name }, kind, where: where.value, at: Date.now() }
  }

  /**
   * Saves or removes a genre. The button changes at once; if the account
   * request fails the change is undone and the toast says so.
   */
  const toggle = async (genre: { id: string, name: string }) => {
    const wasSaved = isSaved(genre.id)
    const before = entries.value
    entries.value = wasSaved ? removeSave(before, genre.id) : addSave(before, genre)

    if (where.value === 'browser') {
      if (!writeBrowserSaves(browserStorage(), entries.value)) {
        entries.value = before
        show(genre, 'failed')
        return
      }
      show(genre, wasSaved ? 'removed' : 'saved')
      return
    }

    try {
      await api(`/saved-genres/${genre.id}`, { method: wasSaved ? 'DELETE' : 'PUT' })
      show(genre, wasSaved ? 'removed' : 'saved')
    } catch (err) {
      console.error('[saved] could not update saved genre:', err)
      entries.value = before
      show(genre, 'failed')
    }
  }

  /** Keeps several open tabs in step when saves change in another one. */
  const onStorage = (e: StorageEvent) => {
    if (e.key === SAVED_STORAGE_KEY && where.value === 'browser') {
      entries.value = readBrowserSaves(browserStorage())
    }
  }

  return { entries, where, ready, count, isSaved, toggle, sync, toast, moved, onStorage }
}
