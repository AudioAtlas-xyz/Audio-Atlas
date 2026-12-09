/**
 * Saved genres kept in the browser, for visitors who are not signed in.
 *
 * Saves survive closing the tab (localStorage, not sessionStorage) so that
 * "come back to this later" works for someone who never signs in. On sign-in
 * they are moved into the account and cleared from here (see useSaved).
 *
 * Kept free of Nuxt imports so it can be tested on its own.
 */

/** One saved genre. The name is kept so lists render before any request. */
export interface SavedEntry {
  id: string
  name: string
  /** ISO time the genre was saved. */
  savedAt: string
}

export const SAVED_STORAGE_KEY = 'audioatlas:saved:v1'
export const LAST_VISIT_STORAGE_KEY = 'audioatlas:saved:last-visit'

/** The most a browser keeps, matching what the API accepts in one move. */
export const MAX_BROWSER_SAVES = 500

const isEntry = (x: unknown): x is SavedEntry =>
  !!x && typeof x === 'object'
  && typeof (x as SavedEntry).id === 'string' && (x as SavedEntry).id.length > 0
  && typeof (x as SavedEntry).name === 'string'
  && typeof (x as SavedEntry).savedAt === 'string'

/**
 * Reads saves from storage. Anything unreadable (storage blocked, a value
 * another version wrote, hand edits) reads as no saves rather than throwing:
 * a broken list must never take a page down.
 */
export function readBrowserSaves(storage: Pick<Storage, 'getItem'> | null | undefined): SavedEntry[] {
  try {
    const raw = storage?.getItem(SAVED_STORAGE_KEY)
    if (!raw) return []
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return []
    const seen = new Set<string>()
    return parsed.filter(isEntry).filter(e => !seen.has(e.id) && seen.add(e.id)).slice(0, MAX_BROWSER_SAVES)
  } catch {
    return []
  }
}

/** Writes saves; returns false when the browser refuses (private mode, quota). */
export function writeBrowserSaves(storage: Pick<Storage, 'setItem' | 'removeItem'> | null | undefined, entries: SavedEntry[]): boolean {
  try {
    if (!storage) return false
    if (entries.length === 0) storage.removeItem(SAVED_STORAGE_KEY)
    else storage.setItem(SAVED_STORAGE_KEY, JSON.stringify(entries.slice(0, MAX_BROWSER_SAVES)))
    return true
  } catch {
    return false
  }
}

/** Adds a genre at the top of the list, or leaves the list as it is if it is already there. */
export function addSave(entries: SavedEntry[], genre: { id: string, name: string }, now: Date = new Date()): SavedEntry[] {
  if (entries.some(e => e.id === genre.id)) return entries
  return [{ id: genre.id, name: genre.name, savedAt: now.toISOString() }, ...entries].slice(0, MAX_BROWSER_SAVES)
}

export function removeSave(entries: SavedEntry[], id: string): SavedEntry[] {
  return entries.filter(e => e.id !== id)
}

/**
 * Reads the previous visit to the Saved page and records this one. Returns the
 * previous time, or null on a first visit or when storage is unavailable.
 */
export function takeLastVisit(storage: Pick<Storage, 'getItem' | 'setItem'> | null | undefined, now: Date = new Date()): Date | null {
  try {
    const raw = storage?.getItem(LAST_VISIT_STORAGE_KEY)
    storage?.setItem(LAST_VISIT_STORAGE_KEY, now.toISOString())
    const prev = raw ? new Date(raw) : null
    return prev && !Number.isNaN(prev.getTime()) && prev < now ? prev : null
  } catch {
    return null
  }
}

/** "Today", "Yesterday", "3 Dec", "28 Nov 2025": when a genre was saved, in the visitor's time zone. */
export function savedWhen(iso: string | null | undefined, now: Date = new Date()): string {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  const day = (x: Date) => new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime()
  const diff = Math.round((day(now) - day(d)) / 86_400_000)
  if (diff <= 0) return 'Today'
  if (diff === 1) return 'Yesterday'
  return d.toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    ...(d.getFullYear() === now.getFullYear() ? {} : { year: 'numeric' })
  })
}
