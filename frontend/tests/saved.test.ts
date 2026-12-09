import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ref, type Ref } from 'vue'
import {
  addSave,
  LAST_VISIT_STORAGE_KEY,
  readBrowserSaves,
  removeSave,
  SAVED_STORAGE_KEY,
  savedWhen,
  takeLastVisit,
  writeBrowserSaves
} from '~/utils/savedGenres'
import { ringsPath, viewCentre } from '~/utils/orthographic'
import { __setMockApiFunction } from '#imports'

// useSaved reads Nuxt's useState and the app's useApi as auto-imports.
const states = new Map<string, Ref<unknown>>()
const apiCalls: Array<{ url: string, method?: string, body?: unknown }> = []
let apiImpl: (url: string, opts?: { method?: string, body?: unknown }) => Promise<unknown> = async () => null
vi.stubGlobal('useState', <T>(key: string, init: () => T) => {
  if (!states.has(key)) states.set(key, ref(init()))
  return states.get(key) as Ref<T>
})
// useApi comes from the shared Nuxt shim (see vitest.config.ts).
__setMockApiFunction((async (url: string, opts?: { method?: string, body?: unknown }) => {
  apiCalls.push({ url, method: opts?.method, body: opts?.body })
  return apiImpl(url, opts)
}) as never)
const { useSaved } = await import('~/composables/useSaved')

beforeEach(() => {
  states.clear()
  apiCalls.length = 0
  apiImpl = async () => null
  localStorage.clear()
})

describe('browser saves', () => {
  it('reads nothing from empty, broken or foreign storage', () => {
    expect(readBrowserSaves(localStorage)).toEqual([])
    localStorage.setItem(SAVED_STORAGE_KEY, '{not json')
    expect(readBrowserSaves(localStorage)).toEqual([])
    localStorage.setItem(SAVED_STORAGE_KEY, JSON.stringify([{ id: 'a', name: 'A', savedAt: 'x' }, { id: 5 }, { id: 'a', name: 'dup', savedAt: 'y' }]))
    expect(readBrowserSaves(localStorage).map(e => e.name)).toEqual(['A'])
    expect(readBrowserSaves(null)).toEqual([])
  })

  it('adds at the top once, removes, and clears storage when empty', () => {
    const now = new Date('2026-12-09T12:00:00Z')
    let list = addSave([], { id: 'a', name: 'Highlife' }, now)
    list = addSave(list, { id: 'b', name: 'Fado' }, now)
    list = addSave(list, { id: 'a', name: 'Highlife' }, now)
    expect(list.map(e => e.id)).toEqual(['b', 'a'])
    expect(writeBrowserSaves(localStorage, list)).toBe(true)
    expect(readBrowserSaves(localStorage)).toEqual(list)
    expect(writeBrowserSaves(localStorage, removeSave(removeSave(list, 'a'), 'b'))).toBe(true)
    expect(localStorage.getItem(SAVED_STORAGE_KEY)).toBeNull()
  })

  it('reports a browser that refuses to store', () => {
    const refusing = {
      setItem: () => {
        throw new Error('quota')
      },
      removeItem: () => {}
    }
    expect(writeBrowserSaves(refusing, [{ id: 'a', name: 'A', savedAt: 'x' }])).toBe(false)
  })

  it('remembers the last visit and returns the one before', () => {
    const first = new Date('2026-12-01T10:00:00Z')
    const second = new Date('2026-12-09T10:00:00Z')
    expect(takeLastVisit(localStorage, first)).toBeNull()
    expect(takeLastVisit(localStorage, second)?.toISOString()).toBe(first.toISOString())
    expect(localStorage.getItem(LAST_VISIT_STORAGE_KEY)).toBe(second.toISOString())
  })

  it('says when in plain words', () => {
    const now = new Date(2026, 11, 9, 15)
    expect(savedWhen(new Date(2026, 11, 9, 9).toISOString(), now)).toBe('Today')
    expect(savedWhen(new Date(2026, 11, 8, 23).toISOString(), now)).toBe('Yesterday')
    expect(savedWhen(new Date(2026, 11, 3).toISOString(), now)).toBe('3 Dec')
    expect(savedWhen(new Date(2025, 10, 28).toISOString(), now)).toBe('28 Nov 2025')
    expect(savedWhen('nonsense', now)).toBe('')
  })
})

describe('useSaved', () => {
  it('keeps saves in the browser when signed out, with a toast', async () => {
    const saved = useSaved()
    await saved.sync(null)
    await saved.toggle({ id: 'g1', name: 'Highlife' })
    expect(saved.isSaved('g1')).toBe(true)
    expect(readBrowserSaves(localStorage).map(e => e.id)).toEqual(['g1'])
    expect(saved.toast.value).toMatchObject({ kind: 'saved', where: 'browser' })
    expect(apiCalls).toEqual([])

    await saved.toggle({ id: 'g1', name: 'Highlife' })
    expect(saved.isSaved('g1')).toBe(false)
    expect(saved.toast.value?.kind).toBe('removed')
  })

  it('moves browser saves into the account on sign-in, once, and clears the browser copy', async () => {
    writeBrowserSaves(localStorage, [
      { id: 'g1', name: 'Highlife', savedAt: '2026-12-08T10:00:00.000Z' },
      { id: 'g2', name: 'Afrobeat', savedAt: '2026-12-07T10:00:00.000Z' }
    ])
    apiImpl = async (url) => {
      if (url === '/saved-genres/merge') return { added: 1, alreadySaved: 1, skipped: 0, total: 4 }
      if (url === '/saved-genres') return [{ id: 'g1', name: 'Highlife', countries: [], savedAt: '2026-12-08T10:00:00Z' }]
      return null
    }
    const saved = useSaved()
    await saved.sync('user-1')
    await saved.sync('user-1')

    expect(apiCalls.filter(c => c.url === '/saved-genres/merge')).toHaveLength(1)
    expect(apiCalls[0]?.body).toEqual({ saves: [
      { genreId: 'g1', savedAt: '2026-12-08T10:00:00.000Z' },
      { genreId: 'g2', savedAt: '2026-12-07T10:00:00.000Z' }
    ] })
    expect(localStorage.getItem(SAVED_STORAGE_KEY)).toBeNull()
    expect(saved.moved.value).toEqual({ moved: 2, hadBefore: 3, total: 4 })
    expect(saved.where.value).toBe('account')
    expect(saved.isSaved('g1')).toBe(true)
  })

  it('keeps the browser copy when the move fails, so nothing is lost', async () => {
    writeBrowserSaves(localStorage, [{ id: 'g1', name: 'Highlife', savedAt: '2026-12-08T10:00:00.000Z' }])
    apiImpl = async (url) => {
      if (url === '/saved-genres/merge') throw new Error('offline')
      return []
    }
    vi.spyOn(console, 'error').mockImplementation(() => {})
    const saved = useSaved()
    await saved.sync('user-1')
    expect(readBrowserSaves(localStorage)).toHaveLength(1)
    expect(saved.moved.value).toBeNull()
  })

  it('undoes an account save the API refused and says so', async () => {
    apiImpl = async (url, opts) => {
      if (url === '/saved-genres') return []
      if (opts?.method === 'PUT') throw new Error('500')
      return null
    }
    vi.spyOn(console, 'error').mockImplementation(() => {})
    const saved = useSaved()
    await saved.sync('user-1')
    await saved.toggle({ id: 'g9', name: 'Fado' })
    expect(saved.isSaved('g9')).toBe(false)
    expect(saved.toast.value).toMatchObject({ kind: 'failed', where: 'account' })
  })
})

describe('saved globe projection', () => {
  it('faces the middle of the saved countries', () => {
    const [lon, lat] = viewCentre([[-1, 8], [8, 10]])
    expect(lon).toBeCloseTo(3.5, 0)
    expect(lat).toBeCloseTo(9, 0)
    const [pacific] = viewCentre([[179, -17], [-179, -14]])
    expect(Math.abs(pacific)).toBeGreaterThan(170)
  })

  it('draws a country on the near side and skips one wholly behind', () => {
    const square: Array<[number, number]> = [[0, 0], [10, 0], [10, 10], [0, 10], [0, 0]]
    expect(ringsPath([square], [5, 5], 100)).toMatch(/^M.+Z$/)
    expect(ringsPath([square], [-175, -5], 100)).toBe('')
  })
})
