import { defineComponent, h } from 'vue'
import { mount } from '@vue/test-utils'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import type { NestedGenre } from '~/types/nestedgenre'
import { firstSentence } from '~/utils/genreSummary'
import CountryGenreList from '~/components/CountryGenreList.vue'

const playCalls = vi.hoisted(() => [] as Array<{ ids: string[], id: string | null, from: string | null }>)
vi.mock('~/composables/useNowPlaying', async () => {
  const { ref } = await import('vue')
  const currentId = ref<string | null>(null)
  return {
    useNowPlaying: () => ({
      currentId,
      play: (genres: NestedGenre[], id: string | null, from: string | null) => {
        playCalls.push({ ids: genres.map(g => g.id), id, from })
        currentId.value = id
      }
    })
  }
})

const stubs = {
  NuxtLink: defineComponent({
    props: ['to'],
    setup(props, { slots }) {
      return () => h('a', { href: props.to }, slots.default?.())
    }
  }),
  UInput: defineComponent({
    props: ['modelValue', 'placeholder'],
    emits: ['update:modelValue'],
    setup(props, { emit }) {
      return () => h('input', {
        'value': props.modelValue,
        'placeholder': props.placeholder,
        'data-test': 'filter',
        'onInput': (e: Event) => emit('update:modelValue', (e.target as HTMLInputElement).value)
      })
    }
  }),
  UButton: defineComponent({
    emits: ['click'],
    setup(_, { slots, emit, attrs }) {
      return () => h('button', { ...attrs, onClick: () => emit('click') }, slots.default?.())
    }
  })
}

const genre = (name: string, extra: Partial<NestedGenre> = {}): NestedGenre =>
  ({ id: `id-${name}`, name, description: `${name} is a style. It has a second sentence.`, ...extra })

const many = (n: number) => Array.from({ length: n }, (_, i) => genre(`Genre ${String(i).padStart(2, '0')}`))

const mountList = (genres: NestedGenre[]) =>
  mount(CountryGenreList, { props: { genres, countryName: 'United Kingdom' }, global: { stubs } })

const names = (w: ReturnType<typeof mountList>) =>
  w.findAll('[data-test="genre-row"] a').map(a => a.find('span span').text())

describe('CountryGenreList', () => {
  beforeEach(() => {
    playCalls.length = 0
  })

  it('renders each genre as one link to its page, with year and first sentence, and no per-card "See Genre Detail"', () => {
    const w = mountList([genre('Grime', { startYear: 2002 }), genre('Folk')])
    const rows = w.findAll('[data-test="genre-row"]')
    expect(rows).toHaveLength(2)
    expect(rows[1]!.find('a').attributes('href')).toBe('/genre/grime')
    expect(rows[1]!.text()).toContain('2002')
    expect(rows[1]!.text()).toContain('Grime is a style.')
    expect(rows[1]!.text()).not.toContain('second sentence')
    expect(w.text()).not.toContain('See Genre Detail')
  })

  it('shows play only for genres with a song, and plays from the country\'s playable genres', async () => {
    const w = mountList([genre('Grime', { exampleSongYoutubeId: 'abcdefghijk' }), genre('Folk')])
    const buttons = w.findAll('[data-test="genre-row"] button')
    expect(buttons).toHaveLength(1)
    expect(buttons[0]!.attributes('aria-label')).toBe('Play Grime')
    await buttons[0]!.trigger('click')
    expect(playCalls).toEqual([{ ids: ['id-Grime'], id: 'id-Grime', from: 'United Kingdom' }])
  })

  it('hides the filter for short lists', () => {
    expect(mountList(many(11)).find('[data-test="filter"]').exists()).toBe(false)
    expect(mountList(many(12)).find('[data-test="filter"]').exists()).toBe(true)
  })

  it('filters by name or alias and says when nothing matches', async () => {
    const list = [...many(12), genre('Grime', { aliases: ['Eskibeat'] })]
    const w = mountList(list)
    await w.get('[data-test="filter"]').setValue('eski')
    expect(names(w)).toEqual(['Grime'])
    await w.get('[data-test="filter"]').setValue('zzz')
    expect(w.findAll('[data-test="genre-row"]')).toHaveLength(0)
    expect(w.text()).toContain('No genre from United Kingdom matches')
  })

  it('sorts A to Z, then oldest first with undated genres last', async () => {
    const list = [...many(10), genre('Jungle', { startYear: 1992 }), genre('Acid House', { startYear: 1987 })]
    const w = mountList(list)
    expect(names(w).slice(0, 2)).toEqual(['Acid House', 'Genre 00'])
    const sortButton = w.findAll('button').find(b => b.text() === 'A to Z')!
    await sortButton.trigger('click')
    expect(names(w).slice(0, 3)).toEqual(['Acid House', 'Jungle', 'Genre 00'])
  })
})

describe('firstSentence', () => {
  it('keeps abbreviations and decimals inside the sentence', () => {
    expect(firstSentence('Rose in the U.S. charts c. 1920 with Dr. Dre. Later it spread.')).toBe('Rose in the U.S. charts c. 1920 with Dr. Dre.')
  })
  it('falls back to the whole text', () => {
    expect(firstSentence('  No full stop here ')).toBe('No full stop here')
    expect(firstSentence(undefined)).toBe('')
  })
})
