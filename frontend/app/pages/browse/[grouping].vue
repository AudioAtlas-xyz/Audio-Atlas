<script setup lang="ts">
import { countryPath, genrePath } from '~/utils/genreSlug'
import { computed, onMounted } from 'vue'
import { useRoute, useAsyncData, useApi } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { listNames, toMetaDescription } from '~/utils/seo'
import type { Genre } from '~/types/genre'
import { useGroupings } from '~/composables/useGroupings'
import { groupingPath } from '~/utils/geography'

const route = useRoute()
const { api } = useApi()

const grouping = computed(() => route.params.grouping as string)

const { data: genres, pending, error, refresh } = await useAsyncData<Genre[]>(
  () => `browse-${grouping.value}`,
  () => api<Genre[]>(`/genres/browse/${encodeURIComponent(grouping.value)}`),
  { default: () => [] }
)

/**
 * Countries in this continent or region that have documented genres, each
 * linking to its country page. Only the fields needed here are kept, so the
 * prerendered payload stays small.
 */
const { data: allCountries } = await useAsyncData<Array<{ id: string, name: string, region?: string, continent?: string }>>(
  'browse-country-list',
  async () => {
    const list = await api<Array<{ id: string, name: string, region?: string, continent?: string }>>('/countries/all')
    return list.map(({ id, name, region, continent }) => ({ id, name, region, continent }))
  },
  { default: () => [] }
)

const countries = computed(() => {
  const counts = new Map<string, number>()
  for (const g of genres.value) {
    for (const c of g.countries ?? []) counts.set(c.id, (counts.get(c.id) ?? 0) + 1)
  }
  return allCountries.value
    .filter(c => (c.continent === grouping.value || c.region === grouping.value) && counts.has(c.id))
    .map(c => ({ ...c, genreCount: counts.get(c.id)! }))
    .sort((a, b) => a.name.localeCompare(b.name))
})

/**
 * Breadcrumbs: Explore > continent > region. A region page names its
 * continent, which the taxonomy supplies.
 */
const { data: groupings } = await useGroupings()
const parentContinent = computed(() =>
  groupings.value.find(g => g.continent !== grouping.value && g.regions.some(r => r.region === grouping.value))?.continent
)
const breadcrumbItems = computed(() => [
  { label: 'Explore', to: '/' },
  ...(parentContinent.value ? [{ label: parentContinent.value, to: groupingPath(parentContinent.value) }] : []),
  { label: grouping.value, to: groupingPath(grouping.value), active: true }
])

// A failed fetch during prerender bakes an error into the static page. Retry on
// the client so visitors still get the list, and keep the broken copy out of
// search results.
onMounted(() => {
  if (error.value) refresh()
})

const seoDescription = computed(() => {
  const names = listNames(genres.value.map(g => g.name))
  return toMetaDescription(names
    ? `${genres.value.length} music genres from ${grouping.value}, including ${names}. Explore their origins, instruments and example songs on Audio Atlas.`
    : `Music genres from ${grouping.value} on Audio Atlas, a community-built map of the world's music.`)
})

useContentPageSeo(() => ({
  title: grouping.value ? `Music genres of ${grouping.value}` : 'Browse',
  description: seoDescription.value,
  indexable: !error.value && genres.value.length > 0,
  entityLoaded: !!grouping.value,
  pageType: 'CollectionPage',
  breadcrumbs: grouping.value
    ? [
        ...(parentContinent.value ? [{ name: parentContinent.value, path: groupingPath(parentContinent.value) }] : []),
        { name: grouping.value, path: groupingPath(grouping.value) }
      ]
    : []
}))
</script>

<template>
  <div class="bg-bg text-space-50">

    <!-- HERO -->
    <section class="border-b border-border bg-bg">
      <div class="mx-auto max-w-[1200px] px-6 py-8 sm:px-10 lg:py-10">
        <UBreadcrumb
          class="mb-6"
          :items="breadcrumbItems"
          :ui="{ separator: 'i-heroicons-chevron-right-20-solid' }"
        >
          <template #item-label="{ item, active }">
            <span :class="active ? 'text-aurora font-semibold' : 'text-muted'">
              {{ item.label }}
            </span>
          </template>
        </UBreadcrumb>
        <h1 class="font-display text-5xl tracking-[-0.04em] text-space-50 sm:text-[52px]">
          {{ grouping }}
        </h1>
        <p class="mt-3 text-sm text-meta">
          <template v-if="!pending">
            {{ genres.length }} {{ genres.length === 1 ? 'genre' : 'genres' }} documented from {{ grouping }}
          </template>
        </p>
      </div>
    </section>

    <!-- CONTINENT / REGION NAVIGATION -->
    <GroupingNav :grouping="grouping" />

    <!-- COUNTRIES -->
    <nav
      v-if="countries.length"
      class="border-b border-border bg-surface"
      :aria-label="`Countries in ${grouping}`"
    >
      <div class="mx-auto flex max-w-[1200px] flex-col gap-2 px-6 py-4 sm:px-10">
        <p class="font-mono text-[10px] uppercase tracking-[0.15em] text-meta">
          Countries in {{ grouping }}
        </p>
        <ul class="flex flex-wrap gap-2">
          <li
            v-for="country in countries"
            :key="country.id"
          >
            <NuxtLink
              :to="countryPath(country)"
              class="group inline-flex items-center gap-1.5 rounded-md border border-border bg-surface-2 px-3 py-1.5 text-xs text-label transition-colors hover:border-aurora hover:text-aurora"
            >
              {{ country.name }}
              <span class="font-mono text-meta group-hover:text-aurora">{{ country.genreCount }}</span>
            </NuxtLink>
          </li>
        </ul>
      </div>
    </nav>

    <!-- GENRE GRID -->
    <section class="mx-auto max-w-[1200px] px-6 py-8 sm:px-10 lg:py-10">

      <!-- LOADING -->
      <div v-if="pending" class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <USkeleton v-for="i in 9" :key="i" class="h-20 rounded-md bg-surface-2" />
      </div>

      <!-- ERROR -->
      <UAlert
        v-else-if="error"
        color="error"
        variant="soft"
        title="Could not load genres"
        :description="error.message"
      />

      <!-- EMPTY -->
      <UAlert
        v-else-if="!genres.length"
        color="neutral"
        variant="soft"
        title="No genres found"
        :description="`No genres have been documented for ${grouping} yet.`"
      />

      <!-- GENRES -->
      <div v-else class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <NuxtLink
          v-for="genre in genres"
          :key="genre.id"
          :to="genrePath(genre)"
          class="group block rounded-md border border-border bg-surface px-4 py-3 transition-colors hover:border-aurora hover:bg-surface-2"
        >
          <p class="font-display text-base text-space-50 transition-colors group-hover:text-aurora">
            {{ genre.name }}
          </p>
          <p v-if="genre.countries?.length" class="mt-1 text-[11px] text-meta">
            {{ genre.countries.map(c => c.name).join(' · ') }}
          </p>
        </NuxtLink>
      </div>

    </section>
  </div>
</template>
