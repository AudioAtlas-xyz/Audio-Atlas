<script setup lang="ts">
import { countryPath, genrePath } from '~/utils/genreSlug'
import { ref, watch, onMounted, onUnmounted, computed } from 'vue'
import type { Genre } from '~/types/genre'
import type { Country } from '~/types/country'
import { useApi } from '@/composables/useApi'
import { useGroupings } from '~/composables/useGroupings'
import { REGION_ALIASES, groupingPath } from '~/utils/geography'

const { api } = useApi()

const searchTerm = ref('')
const loading = ref(false)
const genres = ref<Genre[]>([])
const hasSearched = ref(false)

// used by the outside-click handler
const wrapperRef = ref<HTMLElement | null>(null)

// reset everything — called on result click and on outside click
function closeDropdown() {
  searchTerm.value = ''
  genres.value = []
  hasSearched.value = false
  loading.value = false
}

function handleOutsideClick(e: MouseEvent) {
  if (!wrapperRef.value) return
  if (wrapperRef.value.contains(e.target as Node)) return
  closeDropdown()
}

/**
 * "/" focuses search from anywhere, unless the visitor is typing. The header
 * renders this component twice (desktop bar and phone menu), so only the
 * visible one responds.
 */
function handleSlash(e: KeyboardEvent) {
  if (e.key !== '/' || e.metaKey || e.ctrlKey || e.altKey) return
  const target = e.target as HTMLElement | null
  if (target?.closest('input, textarea, select, [contenteditable="true"]')) return
  const wrapper = wrapperRef.value
  if (!wrapper || wrapper.offsetParent === null) return
  const input = wrapper.querySelector('input')
  if (!input) return
  e.preventDefault()
  input.focus()
}

onMounted(() => {
  if (typeof window !== 'undefined') {
    window.addEventListener('mousedown', handleOutsideClick)
    window.addEventListener('keydown', handleSlash)
  }
})

onUnmounted(() => {
  if (typeof window !== 'undefined') {
    window.removeEventListener('mousedown', handleOutsideClick)
    window.removeEventListener('keydown', handleSlash)
  }
})

// Fetch all countries once and filter locally (~200 rows, tiny payload).
const allCountries = ref<Country[]>([])

onMounted(async () => {
  try {
    allCountries.value = await api<Country[]>('/countries/all')
  } catch (error) {
    console.error('Failed to load countries for search:', error)
    allCountries.value = []
  }
})

// Local country filter, capped so the dropdown stays short.
const countryMatches = computed<Country[]>(() => {
  const q = searchTerm.value.trim().toLowerCase()
  if (q.length < 2) return []

  return allCountries.value
    .filter(c => c.name?.toLowerCase().includes(q))
    .slice(0, 5)
})

type GroupingResult = { label: string, type: 'Continent' | 'Region', genreCount: number | null, alias?: string }

// The continent and region taxonomy, shared with the header's Browse menu.
const { data: groupings } = useGroupings()

/**
 * Continents and regions matching the search, best match first: a name that
 * starts with the search beats one that only contains it. Other names people
 * use ("West Africa", "Middle East") find the region the catalogue names
 * differently, and say which name matched.
 */
const groupingMatches = computed<GroupingResult[]>(() => {
  const q = searchTerm.value.trim().toLowerCase()
  if (q.length < 2) return []

  const all: GroupingResult[] = []
  for (const g of groupings.value) {
    all.push({ label: g.continent, type: 'Continent', genreCount: g.genreCount })
    for (const r of g.regions) {
      if (r.region !== g.continent) all.push({ label: r.region, type: 'Region', genreCount: r.genreCount })
    }
  }
  // Taxonomy unavailable: fall back to the names on the country list.
  if (!all.length) {
    const seen = new Set<string>()
    for (const c of allCountries.value) {
      for (const [value, type] of [[c.continent, 'Continent'], [c.region, 'Region']] as const) {
        if (!value || seen.has(value)) continue
        seen.add(value)
        all.push({ label: value, type, genreCount: null })
      }
    }
  }

  const scored: Array<{ result: GroupingResult, score: number }> = []
  for (const g of all) {
    const name = g.label.toLowerCase()
    const alias = (REGION_ALIASES[g.label] ?? []).find(a => a.toLowerCase().includes(q))
    if (name.startsWith(q)) scored.push({ result: g, score: 0 })
    else if (name.includes(q)) scored.push({ result: g, score: 1 })
    else if (alias) scored.push({ result: { ...g, alias }, score: 2 })
  }

  const rank = (r: GroupingResult) => (r.type === 'Continent' ? 0 : 1)
  return scored
    .sort((a, b) => a.score - b.score || rank(a.result) - rank(b.result))
    .slice(0, 5)
    .map(x => x.result)
})

const hasResults = computed(
  () => genres.value.length > 0 || countryMatches.value.length > 0 || groupingMatches.value.length > 0
)

let timeout: ReturnType<typeof setTimeout> | null = null
let logTimeout: ReturnType<typeof setTimeout> | null = null

async function logSearchEvent(term: string, resultCount: number) {
  try {
    await api('/search-events', {
      method: 'POST',
      body: { term, resultCount }
    })
  } catch { /* fire-and-forget: logging must never affect search UX */ }
}

watch(searchTerm, (value) => {
  if (timeout) clearTimeout(timeout)
  if (logTimeout) clearTimeout(logTimeout)

  hasSearched.value = false

  if (!value || value.trim().length < 2) {
    genres.value = []
    loading.value = false
    return
  }

  timeout = setTimeout(async () => {
    loading.value = true

    try {
      genres.value = await api<Genre[]>(
        `/genres/search/${encodeURIComponent(value)}`
      )
    } catch (error) {
      console.error('Search failed:', error)
      genres.value = []
    } finally {
      loading.value = false
      hasSearched.value = true
    }
  }, 200)

  // Separate 500ms debounce for logging — fires after typing pauses,
  // capturing intentful searches (including zero-result ones).
  logTimeout = setTimeout(() => {
    if (!hasSearched.value) return
    const total = genres.value.length + countryMatches.value.length + groupingMatches.value.length
    void logSearchEvent(value.trim(), total)
  }, 500)
})
</script>

<template>
  <div ref="wrapperRef" class="search-wrapper">
    <UInput
      v-model="searchTerm"
      placeholder="Search genres and places"
      icon="i-lucide-search"
      class="search-input"
      aria-keyshortcuts="/"
    >
      <template #trailing>
        <kbd
          class="search-kbd"
          aria-hidden="true"
        >/</kbd>
      </template>
    </UInput>

    <!-- RESULTS -->
    <div
      v-if="hasResults"
      class="search-dropdown"
    >
      <!-- CONTINENTS & REGIONS -->
      <template v-if="groupingMatches.length">
        <p class="search-section-label">
          Continents &amp; regions
        </p>
        <NuxtLink
          v-for="g in groupingMatches"
          :key="`grouping-${g.label}`"
          :to="groupingPath(g.label)"
          class="search-result"
          @click="closeDropdown"
        >
          <strong>{{ g.label }}</strong>
          <span>
            {{ g.type }}<template v-if="g.alias"> · also called {{ g.alias }}</template><template v-if="g.genreCount !== null"> · {{ g.genreCount }} {{ g.genreCount === 1 ? 'genre' : 'genres' }}</template>
          </span>
        </NuxtLink>
      </template>

      <!-- COUNTRIES -->
      <template v-if="countryMatches.length">
        <p class="search-section-label">Countries</p>
        <NuxtLink
          v-for="country in countryMatches"
          :key="`country-${country.id}`"
          :to="countryPath(country)"
          class="search-result"
          @click="closeDropdown"
        >
          <strong>{{ country.name }}</strong>
          <span v-if="country.region || country.continent">
            {{ [country.region, country.continent].filter(Boolean).join(' · ') }}
          </span>
        </NuxtLink>
      </template>

      <!-- GENRES -->
      <template v-if="genres.length">
        <p class="search-section-label">Genres</p>
        <NuxtLink
          v-for="genre in genres"
          :key="`genre-${genre.id}`"
          :to="genrePath(genre)"
          class="search-result"
          @click="closeDropdown"
        >
          <strong>{{ genre.name }} | {{ genre.countries?.[0]?.name || 'Unknown' }}</strong>
          <span>{{ genre.description }}</span>
        </NuxtLink>
      </template>
    </div>

    <!-- EMPTY -->
    <div
      v-else-if="hasSearched && !loading && searchTerm.trim().length >= 2"
      class="search-dropdown"
    >
      <div class="search-result">
        <strong>No genres, countries or regions found</strong>
      </div>
    </div>
  </div>
</template>

<style>
.search-wrapper {
  position: relative;
  width: 18rem;
  flex-shrink: 0;
}

.search-input {
  width: 100%;
}

.search-dropdown {
  position: absolute;
  top: calc(100% + 0.5rem);
  left: 0;
  right: 0;
  z-index: 100;

  max-height: 24rem;
  overflow-y: auto;

  padding: 0.5rem;
  border-radius: 14px;
  border: 1px solid color-mix(in srgb, var(--color-accent-soft) 18%, transparent);
  background: var(--color-surface);
}

.search-section-label {
  margin: 0.25rem 0.5rem;
  font-family: var(--font-mono);
  font-size: 0.65rem;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--color-meta);
}

.search-result {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;

  padding: 0.75rem;
  border-radius: 10px;

  color: var(--color-accent-soft);
  text-decoration: none;
}

.search-result:hover {
  background: rgba(255, 255, 255, 0.06);
}

.search-result strong {
  color: var(--color-aurora);
  font-size: 0.9rem;
}

.search-result span {
  color: color-mix(in srgb, var(--color-accent-soft) 75%, transparent);
  font-size: 0.8rem;
  line-height: 1.3;
}
.search-kbd {
  padding: 0 0.4rem;
  border: 1px solid var(--color-border-light);
  border-radius: var(--radius-sm);
  font: 500 0.75rem/1.4 var(--font-sans);
  color: var(--color-meta);
}
</style>
