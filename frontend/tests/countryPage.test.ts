import { defineComponent, h, nextTick } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Country } from '~/types/country'

import type { ContentPageSeo } from '~/composables/useContentPageSeo'

import {
  __getNavigations,
  __resetNuxtMocks,
  __setAsyncDataResult,
  __setRoute,
  __setMockApiFunction
} from './support/nuxt-imports'

import CountryPage from '~/pages/country/[slug].vue'

// Slugs resolve through a static index at runtime; here every known slug maps
// to an id of the form "id-<slug>".
const knownSlugs = vi.hoisted(() => new Set<string>())
vi.mock('~/composables/useSlugResolver', () => ({
  useSlugResolver: () => ({
    resolveCountryId: async (slug: string) => (knownSlugs.has(slug) ? `id-${slug}` : null)
  })
}))

function visit(slug: string) {
  __setRoute({}, `/country/${slug}`, { slug })
}

const seoInputs = vi.hoisted(() => [] as Array<() => ContentPageSeo>)
vi.mock('~/composables/useContentPageSeo', () => ({
  useContentPageSeo: (input: () => ContentPageSeo) => { seoInputs.push(input) }
}))
const lastSeo = () => seoInputs.at(-1)!()

const playCalls = vi.hoisted(() => [] as Array<[Array<{ id: string }>, string | null, string | null]>)
vi.mock('~/composables/useNowPlaying', () => ({
  useNowPlaying: () => ({
    play: (genres: Array<{ id: string }>, genreId: string | null, from: string | null) => {
      playCalls.push([genres, genreId, from])
    }
  })
}))

const HeroStub = defineComponent({
  name: 'CountryHeroSection',
  props: ['locationBadges', 'countryName', 'description', 'breadCrumbItems'],
  setup(props, { slots }) {
    return () => h('div', [
      h('pre', { 'data-test': 'hero-props' }, JSON.stringify(props)),
      slots.default?.()
    ])
  }
})

const ButtonStub = defineComponent({
  name: 'UButton',
  emits: ['click'],
  setup(_, { slots, emit }) {
    return () => h('button', { 'data-test': 'button', 'onClick': () => emit('click') }, slots.default?.())
  }
})

const GenreListStub = defineComponent({
  name: 'CountryGenreList',
  props: { genres: { type: Array as () => Array<{ name: string }>, default: () => [] }, countryName: { type: String, default: '' } },
  setup(props) {
    return () => h('div', {}, props.genres.map(g => h('div', { 'data-test': 'genre-card' }, g.name)))
  }
})

const ContributorsCardStub = defineComponent({
  name: 'CountryContributorsCard',
  props: ['contributors'],
  setup(props) {
    return () => h('pre', { 'data-test': 'contributors-props' }, JSON.stringify(props.contributors))
  }
})

const AlertStub = defineComponent({
  name: 'UAlert',
  props: ['title', 'description', 'color', 'variant'],
  setup(props) {
    return () => h('div', { 'data-test': 'alert' }, `${props.title}|${props.description}`)
  }
})

const SkeletonStub = defineComponent({
  name: 'USkeleton',
  setup() {
    return () => h('div', { 'data-test': 'skeleton' })
  }
})

async function renderPage() {
  const TestHarness = defineComponent({
    components: { CountryPage },
    template: '<Suspense><CountryPage /></Suspense>'
  })

  const wrapper = mount(TestHarness, {
    global: {
      stubs: {
        UContainer: {
          setup(_, { slots }) {
            return () => h('div', { 'data-test': 'container' }, slots.default?.())
          }
        },
        UAlert: AlertStub,
        UButton: ButtonStub,
        USkeleton: SkeletonStub,
        CountryHeroSection: HeroStub,
        CountryGenreList: GenreListStub,
        CountryContributorsCard: ContributorsCardStub
      }
    }
  })

  await flushPromises()
  await nextTick()
  await flushPromises()

  return wrapper
}

function createCountry(overrides: Partial<Country> = {}): Country {
  return {
    id: 'country-1',
    name: 'Brazil',
    description: 'Deep rhythmic traditions across multiple regions.',
    continent: 'South America',
    region: 'Americas',
    genres: [
      {
        id: 'genre-1',
        name: 'Samba',
        description: 'Percussive dance music.',
        region: 'Rio de Janeiro',
        aliases: [],
        status: 'Verified'
      }
    ],
    contributors: [
      {
        id: 'c1',
        username: 'ana',
        displayName: 'Ana',
        genresCount: 2
      }
    ],
    ...overrides
  }
}

let mockApi: any

beforeEach(() => {
  __resetNuxtMocks()
  seoInputs.length = 0
  playCalls.length = 0
  // Create a fresh mock for each test
  mockApi = vi.fn()
  __setMockApiFunction(mockApi)
})

describe('country page', () => {
  beforeEach(() => {
    knownSlugs.clear()
    knownSlugs.add('brazil')
  })

  it('resolves the slug, fetches the country and renders it', async () => {
    const country = createCountry()
    mockApi.mockResolvedValue(country)
    visit('brazil')

    const wrapper = await renderPage()
    await flushPromises()

    expect(mockApi).toHaveBeenCalledWith('/countries/id-brazil')

    const heroProps = JSON.parse(wrapper.get('[data-test="hero-props"]').text())
    expect(heroProps.countryName).toBe('Brazil')
    expect(heroProps.breadCrumbItems).toEqual([
      { label: 'Explore', to: '/' },
      { label: 'South America', to: '/browse/South%20America' },
      { label: 'Americas', to: '/browse/Americas' },
      { label: 'Brazil', to: '/country/brazil', active: true }
    ])
    expect(wrapper.findAll('[data-test="genre-card"]').length).toBe(1)
    expect(lastSeo()).toMatchObject({
      title: 'Music of Brazil: genres and traditions',
      description: 'Deep rhythmic traditions across multiple regions.',
      indexable: true,
      entityLoaded: true,
      about: { '@type': 'Country', 'name': 'Brazil' },
      breadcrumbs: [
        { name: 'South America', path: '/browse/South%20America' },
        { name: 'Americas', path: '/browse/Americas' },
        { name: 'Brazil', path: '/country/brazil' }
      ]
    })
    expect(__getNavigations()).toEqual([])
  })

  it('keeps a country with no documented genres out of search results', async () => {
    mockApi.mockResolvedValue(createCountry({ genres: [] }))
    visit('brazil')

    await renderPage()
    await flushPromises()

    expect(lastSeo()).toMatchObject({ indexable: false, entityLoaded: true })
  })

  it('shows not found, noindexed, for an unknown slug', async () => {
    visit('atlantis')

    const wrapper = await renderPage()
    await flushPromises()

    const alerts = wrapper.findAll('[data-test="alert"]').map(n => n.text())
    expect(mockApi).not.toHaveBeenCalled()
    expect(alerts.some(a => a.includes('Country not found'))).toBe(true)
    expect(lastSeo()).toMatchObject({ indexable: false, title: 'Country not found' })
  })

  it('moves a renamed country to its new address', async () => {
    mockApi.mockResolvedValue(createCountry({ name: 'Brasil' }))
    visit('brazil')

    await renderPage()
    await flushPromises()

    expect(__getNavigations()).toEqual(['/country/brasil'])
  })

  it('plays the country\'s genres that have an example song', async () => {
    mockApi.mockResolvedValue(createCountry({
      genres: [
        { id: 'genre-1', name: 'Samba', exampleSongYoutubeId: 'aaaaaaaaaaa' },
        { id: 'genre-2', name: 'Choro', exampleSongYoutubeId: null },
        { id: 'genre-3', name: 'Forro', exampleSongYoutubeId: 'bbbbbbbbbbb' }
      ]
    }))
    visit('brazil')

    const wrapper = await renderPage()
    const listen = wrapper.findAll('[data-test="button"]').find(b => b.text().includes('Listen to Brazil'))
    expect(listen).toBeDefined()
    await listen!.trigger('click')

    expect(playCalls).toHaveLength(1)
    const [genres, genreId, from] = playCalls[0]!
    expect(genres.map(g => g.id)).toEqual(['genre-1', 'genre-3'])
    expect(genreId).toBeNull()
    expect(from).toBe('Brazil')
  })

  it('hides Listen when no genre has an example song', async () => {
    mockApi.mockResolvedValue(createCountry())
    visit('brazil')

    const wrapper = await renderPage()

    expect(wrapper.findAll('[data-test="button"]').some(b => b.text().includes('Listen'))).toBe(false)
  })

  it('handles API error', async () => {
    mockApi.mockRejectedValue(new Error('Backend unavailable'))
    visit('brazil')

    const wrapper = await renderPage()
    await flushPromises()

    const alerts = wrapper.findAll('[data-test="alert"]').map(n => n.text())
    expect(alerts.some(a => a.includes('Could not load country data'))).toBe(true)
  })

  it('renders skeleton state', async () => {
    visit('brazil')
    __setAsyncDataResult({
      data: null,
      pending: true,
      error: null
    })

    const wrapper = await renderPage()
    await flushPromises()

    expect(wrapper.findAll('[data-test="skeleton"]').length).toBeGreaterThan(0)
  })
})
