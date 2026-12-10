<script setup lang="ts">
import { computed, ref, onBeforeUnmount, onMounted, watch } from 'vue'
import type { LocationQuery } from 'vue-router'
import Globe from '@/components/Globe.vue'
import CountryPanel from '@/components/CountryPanel.vue'
import ContinentPanel from '@/components/ContinentPanel.vue'
import { CONTINENTS, CONTINENT_VIEWS, groupingPath } from '~/utils/geography'
import { countryCentre, pickSurpriseCountry } from '~/utils/surprise'
import type { Country } from '~/types/country'

useSeoMeta({
  title: 'Audio Atlas — A living map of the world\'s music',
  description: 'Spin an interactive globe to explore music genres by country. Discover the origins, connections and cultural context of hundreds of genres worldwide.',
  ogTitle: 'Audio Atlas — A living map of the world\'s music',
  ogDescription: 'Spin an interactive globe to explore music genres by country. Discover the origins, connections and cultural context of hundreds of genres worldwide.',
  ogType: 'website'
})

// The title already leads with the brand, so skip the " | Audio Atlas" suffix.
useHead({ titleTemplate: '%s' })

/**
 * Continents, linked from the chips over the globe and from the no-JS
 * fallback. The chips are real links to the continent pages, which is what
 * lets the prerender crawler (and crawlers that do not run JavaScript) reach
 * every browse page; with JavaScript a click opens the continent beside the
 * globe instead.
 */
const continents = CONTINENTS

// Renders edge to edge with no in-flow footer, so the globe is usable without
// scrolling. `default.vue` reads this to drop its page padding and lock scroll.
definePageMeta({ fullBleed: true })

/**
 * Globe — settled and interactive from the first frame. `introEase` only
 * animates the arrival; it never gates input.
 */
const settledPov = { lat: 54, lng: 12, altitude: 2.2 }
const arrivalPov = { lat: 16, lng: 0, altitude: 2.9 }

/**
 * Country panel, driven by the URL so a selection is shareable and the browser
 * Back button closes it.
 */
const route = useRoute()
const router = useRouter()

// The value arrives from the address bar, so treat it as untrusted: only a
// three-letter ISO A3 code is allowed to reach the panel or the API.
const ISO_A3 = /^[A-Za-z]{3}$/

const selectedCountryId = computed<string | null>(() => {
  const raw = route.query.country
  const value = Array.isArray(raw) ? raw[0] : raw

  return typeof value === 'string' && ISO_A3.test(value)
    ? value.toUpperCase()
    : null
})

const handleCountryClick = (country: { isoA3: string } | string) => {
  const iso = typeof country === 'string' ? country : country?.isoA3
  if (!iso) return

  // Clicking a country is the thing the hints teach, so it also dismisses them.
  if (showOnboarding.value) startExploring()

  // A country outside the open continent leaves that continent behind, so
  // closing the country does not bring back an unrelated continent.
  const code = iso.toUpperCase()
  const query: LocationQuery = { ...route.query, country: code }
  const inContinent = countryList.value.some(c =>
    c.isoCode?.toUpperCase() === code && c.continent === selectedContinent.value)
  if (!inContinent) delete query.continent

  router.push({ query })
}

// Closing a country opened from a continent goes back to that continent.
const closeCountryPanel = () => {
  const query = { ...route.query }
  delete query.country

  router.push({ query })
}

/**
 * Continent panel, also driven by the URL (?continent=Africa) so it can be
 * shared. Only the known continent names are accepted.
 */
const selectedContinent = computed<string | null>(() => {
  const raw = route.query.continent
  const value = Array.isArray(raw) ? raw[0] : raw
  return typeof value === 'string' && (CONTINENTS as readonly string[]).includes(value) ? value : null
})

const openContinent = (name: string) => {
  if (showOnboarding.value) startExploring()
  const query: LocationQuery = { ...route.query, continent: name }
  delete query.country
  // Picking the continent already open flies back to it.
  if (selectedContinent.value === name && !route.query.country) flyTo(name)
  router.push({ query })
}

const closeContinentPanel = () => {
  const query = { ...route.query }
  delete query.continent
  router.push({ query })
}

const openCountryFromContinent = (iso: string) => {
  router.push({ query: { ...route.query, country: iso } })
}

/** Countries with their ISO code and continent, for highlighting. Browser only. */
const { api } = useApi()
const { data: countryList } = useLazyAsyncData(
  'globe-country-list',
  () => api<Array<{ id: string, name: string, isoCode?: string, continent?: string }>>('/countries/all'),
  { server: false, default: () => [] }
)

const highlight = computed<string[] | null>(() => {
  const c = selectedContinent.value
  if (!c || !countryList.value.length) return null
  return countryList.value
    .filter(x => x.continent === c && x.isoCode)
    .map(x => x.isoCode!.toUpperCase())
})

// A fresh object each time, so the globe flies even to the same continent.
const globeFocus = ref<{ lat: number, lng: number, altitude: number } | null>(null)
const flyTo = (name: string) => {
  const view = CONTINENT_VIEWS[name]
  if (view) globeFocus.value = { ...view }
}
watch(selectedContinent, (name) => {
  if (name) flyTo(name)
}, { immediate: true })

/**
 * While a panel is open, the globe moves into the space beside it (beside the
 * side panel, above the phone sheet) so the picked continent or country is not
 * hidden behind it. Offsets are in pixels from the centre of the screen.
 */
const viewport = ref({ width: 0, height: 0 })
const syncViewport = () => {
  viewport.value = { width: window.innerWidth, height: window.innerHeight }
}
onMounted(() => {
  syncViewport()
  window.addEventListener('resize', syncViewport)
})
onBeforeUnmount(() => window.removeEventListener('resize', syncViewport))

const globeOffset = computed<[number, number]>(() => {
  const { width, height } = viewport.value
  if (!width || !(selectedCountryId.value || selectedContinent.value)) return [0, 0]
  // Phone: the sheet covers up to 62% of the height (see the panels).
  if (width <= 640) return [0, -Math.round(height * 0.28)]
  // The side panel is at most 28rem wide.
  return [-Math.round(Math.min(448, width) / 2), 0]
})

const onContinentChip = (event: MouseEvent, name: string) => {
  // Let modified clicks open the continent page in a new tab as usual.
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0) return
  event.preventDefault()
  openContinent(name)
}

/**
 * Onboarding — a hint card beside the globe, shown once per browser and
 * re-openable from "How it works". It never covers the globe, so first-time
 * visitors can click a country straight away.
 */
const showOnboarding = ref(false)

onMounted(() => {
  if (!localStorage.getItem('audio_atlas_onboarded')) {
    showOnboarding.value = true
  }
})

function startExploring() {
  localStorage.setItem('audio_atlas_onboarded', '1')
  showOnboarding.value = false
}

/**
 * "Take me somewhere": pick a country with music, fly the globe to it, open
 * its panel and start playing one of its genres. The country is picked first
 * and the genre second (see utils/surprise.ts), so first impressions spread
 * across the map instead of landing on the biggest catalogues.
 */
const genreCounts = useLazyAsyncData(
  'globe-genre-counts',
  () => api<Record<string, number>>('/countries'),
  { server: false, default: () => ({}) }
).data

// Countries with at least one genre, for the first-visit card.
const mappedCountryCount = computed(() => {
  const n = Object.values(genreCounts.value ?? {}).filter(count => count > 0).length
  return n || null
})

const nowPlaying = useNowPlaying()
const surprising = ref(false)
const surpriseError = ref<string | null>(null)

type Shape = { properties?: { iso_a3?: string }, geometry?: Parameters<typeof countryCentre>[0] }
type Marker = { iso_a3?: string, lat: number, lng: number }
let shapes: Promise<[{ features: Shape[] }, Marker[]]> | null = null
const loadShapes = () => {
  // The globe has already fetched both files, so these come from the cache.
  shapes ??= Promise.all([
    fetch('/countries.geojson').then(r => r.json()),
    fetch('/tiny-country-markers.json').then(r => r.json())
  ])
  shapes.catch(() => {
    shapes = null
  })
  return shapes
}

const flyToCountry = async (iso: string) => {
  try {
    const [geo, markers] = await loadShapes()
    const feature = geo.features.find(f => f.properties?.iso_a3?.toUpperCase() === iso)
    const marker = markers.find(m => m.iso_a3?.toUpperCase() === iso)
    const centre = countryCentre(feature?.geometry) ?? (marker ? { lat: marker.lat, lng: marker.lng } : null)
    if (centre) globeFocus.value = { ...centre, altitude: 1.9 }
  } catch {
    // The panel and the music still open; the globe just stays where it is.
  }
}

async function takeMeSomewhere() {
  if (surprising.value) return
  surprising.value = true
  surpriseError.value = null
  try {
    const known = genreCounts.value ?? {}
    const counts = Object.keys(known).length ? known : await api<Record<string, number>>('/countries')
    const tried = new Set<string>(selectedCountryId.value ? [selectedCountryId.value] : [])
    // A country's genres may have no example songs yet: try a few before giving up.
    for (let attempt = 0; attempt < 6; attempt++) {
      const iso = pickSurpriseCountry(counts, tried)
      if (!iso) break
      tried.add(iso)
      const country = await api<Country>(`/countries/${iso}`)
      const playable = (country.genres ?? []).filter(g => g.exampleSongYoutubeId)
      if (playable.length < 2) continue

      if (showOnboarding.value) startExploring()
      nowPlaying.play(playable, null, country.name)
      await router.push({ query: { country: iso } })
      void flyToCountry(iso)
      return
    }
    surpriseError.value = 'Couldn\'t find a country to play just now. Try again.'
  } catch {
    // Say the atlas couldn't be reached, distinctly from "found nothing".
    surpriseError.value = 'Couldn\'t reach the atlas. Check your connection and try again.'
  } finally {
    surprising.value = false
  }
}
</script>

<template>
  <div class="globe-page">
    <!-- Crawlable heading and copy. Visually hidden because the globe is the
         interface, but the page still needs an h1 and a description. -->
    <h1 class="sr-only">
      Audio Atlas
    </h1>
    <p class="sr-only">
      A living map of the world's music. Explore music genres by country on an
      interactive globe, or browse by continent and region.
    </p>

    <!-- Globe -->
    <div class="globe-layer">
      <ClientOnly>
        <Globe
          :intro-complete="true"
          :initial-point-of-view="settledPov"
          :point-of-view="settledPov"
          :intro-ease="arrivalPov"
          :globe-offset="globeOffset"
          :highlight="highlight ?? undefined"
          :focus="globeFocus ?? undefined"
          @country-click="handleCountryClick"
        />

        <!-- Without JS there is no globe at all, so this must never be blank. -->
        <template #fallback>
          <div class="globe-fallback">
            <p>Loading the globe…</p>
            <nav
              class="globe-fallback__links"
              aria-label="Browse by continent"
            >
              <NuxtLink
                v-for="name in continents"
                :key="name"
                :to="groupingPath(name)"
              >
                {{ name }}
              </NuxtLink>
            </nav>
          </div>
        </template>
      </ClientOnly>
    </div>

    <!-- Continents: a quick way into each continent from the globe. -->
    <nav
      class="continent-chips"
      :class="{ 'continent-chips--beside-panel': selectedCountryId || selectedContinent }"
      aria-label="Explore by continent"
    >
      <NuxtLink
        v-for="name in continents"
        :key="name"
        :to="groupingPath(name)"
        class="continent-chip"
        :class="{ 'continent-chip--active': selectedContinent === name }"
        :aria-current="selectedContinent === name ? 'true' : undefined"
        @click="onContinentChip($event, name)"
      >
        {{ name }}
      </NuxtLink>
      <ClientOnly>
        <button
          type="button"
          class="continent-chip surprise-chip"
          :disabled="surprising"
          :aria-busy="surprising"
          @click="takeMeSomewhere"
        >
          <UIcon
            :name="surprising ? 'i-lucide-loader-circle' : 'i-lucide-shuffle'"
            class="surprise-chip__icon"
          />
          Surprise me
        </button>
      </ClientOnly>
    </nav>
    <p
      v-if="surpriseError && !showOnboarding"
      class="surprise-error"
      role="alert"
    >
      {{ surpriseError }}
    </p>

    <!-- Re-open the explainer; the card is otherwise first-visit only. -->
    <button
      v-if="!showOnboarding"
      type="button"
      class="how-it-works"
      @click="showOnboarding = true"
    >
      <UIcon
        name="i-lucide-circle-help"
        class="how-it-works__icon"
      />
      How it works
    </button>

    <!-- Country panel -->
    <CountryPanel
      v-if="selectedCountryId"
      :country-id="selectedCountryId"
      :open="Boolean(selectedCountryId)"
      @close="closeCountryPanel"
    />

    <!-- Continent panel; a country opened from it takes its place until closed. -->
    <ContinentPanel
      v-else-if="selectedContinent"
      :continent="selectedContinent"
      :countries="countryList"
      @close="closeContinentPanel"
      @select-country="openCountryFromContinent"
    />

    <!-- Onboarding hints — client-side only, shown once per browser -->
    <ClientOnly>
      <OnboardingCard
        v-if="showOnboarding"
        :country-count="mappedCountryCount"
        :busy="surprising"
        :error="surpriseError"
        @dismiss="startExploring"
        @surprise="takeMeSomewhere"
      />
    </ClientOnly>
  </div>
</template>

<style scoped>
.globe-page {
  position: relative;
  width: 100%;
  height: 100vh;
  /* dvh tracks mobile browser chrome collapsing; vh above is the fallback. */
  height: 100dvh;
  overflow: hidden;
  color: var(--color-ink);
  background: var(--color-shell);
}

.globe-layer {
  position: fixed;
  inset: 0;
  overflow: hidden;
  pointer-events: auto;

  background: var(--color-bg);
}

.globe-fallback {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  align-items: center;
  justify-content: center;
  height: 100%;
  color: var(--color-label);
  font-size: 0.9rem;
}

.globe-fallback__links {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1rem;
  justify-content: center;
}

.globe-fallback__links a {
  color: var(--color-aurora);
  text-decoration: underline;
}

/* Centred under the header, over the middle of the globe. */
.continent-chips {
  position: fixed;
  z-index: 4;
  top: 4.25rem;
  left: 1.5rem;
  right: 1.5rem;
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 0.4rem;
  pointer-events: none;
}

.continent-chips > * {
  pointer-events: auto;
}

/* With a side panel open (at most 28rem wide), centre them over the globe,
   which moves into the space beside the panel. */
.continent-chips--beside-panel {
  right: calc(min(28rem, 100vw) + 1.5rem);
}

.continent-chip {
  padding: 0.35rem 0.8rem;
  border: 1px solid var(--color-border-light);
  border-radius: 999px;
  background: color-mix(in srgb, var(--color-surface) 88%, transparent);
  color: var(--color-label);
  font-size: 0.8rem;
  text-decoration: none;
  white-space: nowrap;
  transition: color 0.15s ease, border-color 0.15s ease, background 0.15s ease;
}

.continent-chip:hover {
  border-color: var(--color-aurora);
  color: var(--color-ink);
}

.continent-chip--active {
  border-color: var(--color-aurora);
  background: var(--color-aurora);
  color: var(--color-on-aurora);
}

.continent-chip--active:hover {
  color: var(--color-on-aurora);
}

.surprise-chip {
  display: inline-flex;
  gap: 0.35rem;
  align-items: center;
  border-color: color-mix(in srgb, var(--color-aurora) 70%, transparent);
  color: var(--color-accent-soft);
  font-family: inherit;
  cursor: pointer;
}

.surprise-chip:disabled {
  cursor: progress;
}

.surprise-chip__icon {
  width: 0.85rem;
  height: 0.85rem;
}

.surprise-error {
  position: fixed;
  z-index: 4;
  top: 6.6rem;
  left: 50%;
  width: max-content;
  max-width: calc(100vw - 3rem);
  transform: translateX(-50%);
  margin: 0;
  padding: 0.4rem 0.75rem;
  border-radius: 8px;
  background: var(--color-surface);
  color: var(--color-danger);
  font-size: 0.8rem;
}

/* Phones: one row that scrolls sideways under the header. */
@media (max-width: 640px) {
  .continent-chips {
    top: 3.85rem;
    left: 0;
    right: 0;
    flex-wrap: nowrap;
    justify-content: flex-start;
    pointer-events: auto;
    padding: 0 1rem;
    overflow-x: auto;
    scrollbar-width: none;
  }

  .continent-chips::-webkit-scrollbar {
    display: none;
  }
}

.how-it-works {
  position: fixed;
  z-index: 4;
  bottom: 3.25rem;
  left: 1.5rem;
  display: inline-flex;
  gap: 0.4rem;
  align-items: center;
  padding: 0.4rem 0.75rem;
  border: 1px solid color-mix(in srgb, var(--color-accent-soft) 28%, transparent);
  border-radius: 999px;
  background: var(--color-surface);
  color: var(--color-label);
  font-size: 0.75rem;
  cursor: pointer;
  transition: color 0.15s ease, border-color 0.15s ease;
}

.how-it-works:hover {
  border-color: color-mix(in srgb, var(--color-accent-soft) 60%, transparent);
  color: var(--color-ink);
}

.how-it-works__icon {
  width: 0.95rem;
  height: 0.95rem;
}

@media (max-width: 640px) {
  .how-it-works {
    bottom: 3.75rem;
    left: 1rem;
  }
}
</style>
