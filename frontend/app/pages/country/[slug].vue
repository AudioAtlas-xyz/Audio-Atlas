<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRoute, useAsyncData, useApi, createError, navigateTo } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { useNowPlaying } from '~/composables/useNowPlaying'
import { useSlugResolver } from '~/composables/useSlugResolver'
import { countryPath } from '~/utils/genreSlug'
import { geographyTrail } from '~/utils/geography'
import { listNames, toMetaDescription } from '~/utils/seo'
import type { Country } from '~/types/country'

const route = useRoute()
const { api } = useApi()
const { resolveCountryId } = useSlugResolver()

const slug = computed(() => String(route.params.slug ?? '').toLowerCase())

/**
 * Fetch country data. Each page is prerendered with its country baked in, so
 * search engines get the genre list without running JavaScript. `null` means
 * the slug matches no country.
 */
const { data, pending, error, refresh } = await useAsyncData<Country | null>(
  () => `country-page-${slug.value}`,
  async () => {
    const id = await resolveCountryId(slug.value)
    if (!id) return null
    return api<Country>(`/countries/${id}`)
  },
  {
    default: () => null,
    // Use the prerendered copy when the page first loads, but let refresh()
    // below reach the API: by default a static build answers it from the
    // build-time payload too.
    getCachedData: (key, nuxtApp, ctx) => {
      if (ctx.cause === 'refresh:manual') return undefined
      return nuxtApp.isHydrating ? nuxtApp.payload.data[key] : nuxtApp.static.data[key]
    }
  }
)

// A request that failed while prerendering must fail the build (the
// prerenderer retries it first), not ship a page with an error baked in.
if (import.meta.prerender && error.value) {
  throw createError({ statusCode: 502, statusMessage: `Could not load country "${slug.value}": ${error.value.message}`, fatal: true })
}

// The prerendered copy is a snapshot from the last build. Re-read the live
// country so newly added genres show without a redeploy.
onMounted(async () => {
  await refresh()
  const c = data.value
  if (c && countryPath(c) !== decodeURIComponent(route.path).replace(/\/+$/, '')) {
    await navigateTo(countryPath(c), { replace: true })
  }
})

/**
 * Derived state
 */
const country = computed(() => data.value)
const notFound = computed(() => !pending.value && !error.value && !country.value)
const genres = computed(() => country.value?.genres ?? [])
const contributors = computed(() => country.value?.contributors ?? [])
const genreCount = computed(() => genres.value.length)

/**
 * One-click listening, the same as the globe's country panel: "Listen" starts
 * a random genre that has an example song and queues the rest in shuffled
 * order. Playback is site-wide (PlayerBar in the layout), so it carries on
 * when the visitor opens a genre page or goes back to the globe.
 */
const playable = computed(() => genres.value.filter(g => g.exampleSongYoutubeId))
const nowPlaying = useNowPlaying()
const listen = () => {
  nowPlaying.play(playable.value, null, country.value?.name ?? null)
}

/**
 * Breadcrumbs: Explore > continent > region > country, each one a link.
 */
const trail = computed(() => country.value ? geographyTrail([country.value], countryPath) : [])

const breadcrumbItems = computed(() => {
  const items: Array<{ label: string, to: string, active?: boolean }> = [{ label: 'Explore', to: '/' }, ...trail.value]
  const last = items.at(-1)
  if (last && items.length > 1) last.active = true
  // A country with no continent on record still ends with its own name.
  if (country.value && !trail.value.length) items.push({ label: country.value.name, to: countryPath(country.value), active: true })
  return items
})

/**
 * Location badges
 */
const locationBadges = computed(() =>
  [country.value?.region, country.value?.continent]
    .filter((v): v is string => Boolean(v))
    .map(label => ({ label, to: `/browse/${encodeURIComponent(label)}` }))
)

/**
 * Description fallback
 */
const pageDescription = computed(() => {
  return country.value?.description?.trim()
    ? country.value.description
    : 'Country context from the Audio Atlas API will appear here once the backend payload is wired up.'
})

/**
 * Search metadata. A country with no documented genres is served with
 * `noindex, follow` until one is added. The noindex is in the prerendered
 * HTML, which also keeps the page out of sitemap.xml.
 */
const seoDescription = computed(() => {
  const c = country.value
  if (!c) return 'Explore the music genres of countries around the world on Audio Atlas.'
  if (c.description?.trim()) return toMetaDescription(c.description)
  const names = listNames(genres.value.map(g => g.name))
  return toMetaDescription(names
    ? `Music genres from ${c.name}, including ${names}. Explore their origins, instruments and example songs on Audio Atlas.`
    : `Music genres from ${c.name} on Audio Atlas, a community-built map of the world's music.`)
})

useContentPageSeo(() => {
  const c = country.value
  const path = c ? countryPath(c) : `/country/${slug.value}`
  return {
    title: c?.name ? `Music of ${c.name}: genres and traditions` : 'Country not found',
    description: seoDescription.value,
    indexable: !!c && genreCount.value > 0,
    // The URL itself names the country, so the canonical is always safe to emit.
    entityLoaded: true,
    pageType: 'CollectionPage',
    breadcrumbs: c
      ? [
          ...trail.value.slice(0, -1).map(t => ({ name: t.label, path: t.to })),
          { name: c.name, path }
        ]
      : [],
    about: c ? { '@type': 'Country', 'name': c.name } : undefined
  }
})
</script>

<template>
  <div class="bg-bg text-space-50">
    <!-- HERO -->
    <section class="border-b border-border bg-bg">
      <div class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:px-[120px] lg:py-10">
        <!-- LOADING -->
        <div
          v-if="pending && !country"
          class="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px] lg:items-start"
        >
          <div class="space-y-4">
            <USkeleton class="h-14 w-64 rounded-md bg-surface-2" />
            <div class="flex gap-2">
              <USkeleton class="h-6 w-24 rounded-full bg-surface-2" />
              <USkeleton class="h-6 w-20 rounded-full bg-surface-2" />
            </div>
            <USkeleton class="h-20 w-full rounded-md bg-surface-2" />
          </div>

          <div class="space-y-3">
            <USkeleton class="h-10 w-full rounded-md bg-surface-2" />
            <USkeleton class="h-4 w-40 rounded-md bg-surface-2" />
          </div>
        </div>

        <!-- SUCCESS -->
        <CountryHeroSection
          v-else-if="country"
          :location-badges="locationBadges"
          :country-name="country.name"
          :description="pageDescription"
          :bread-crumb-items="breadcrumbItems"
        >
          <div v-if="playable.length">
            <UButton
              icon="i-lucide-play"
              color="primary"
              class="text-on-aurora"
              @click="listen"
            >
              Listen to {{ country.name }}
            </UButton>
          </div>
        </CountryHeroSection>

        <!-- ERROR -->
        <UAlert
          v-else-if="error"
          color="error"
          variant="soft"
          title="Could not load country data"
          :description="error?.message || 'Unknown error'"
        />

        <!-- NOT FOUND -->
        <UAlert
          v-else-if="notFound"
          color="warning"
          variant="soft"
          title="Country not found"
          description="No country in the atlas has this address. Try searching for it, or pick it on the globe."
        />
      </div>
    </section>

    <!-- STATS -->
    <section class="border-y border-border bg-surface">
      <div class="mx-auto max-w-[1200px] px-6 py-3 sm:px-10 lg:px-[120px]">
        <div class="space-y-1">
          <p class="font-display text-xl text-aurora">
            {{ genreCount }}
          </p>
          <p class="text-[11px] text-meta">
            Genres documented
          </p>
        </div>
      </div>
    </section>

    <!-- CONTENT -->
    <section class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:px-[120px] lg:py-10">
      <div class="border-b border-border pb-4">
        <h2 class="font-display text-[28px] tracking-[-0.02em] text-space-50">
          Genres
        </h2>
        <p class="mt-2 text-xs text-meta">
          {{ genreCount }} {{ genreCount === 1 ? 'genre' : 'genres' }} from
          {{ country?.name || 'this country' }} documented in Audio Atlas
        </p>
      </div>

      <!-- The genre list takes the full width so its two columns have room
           for a summary; contributors follow it. -->
      <div class="flex flex-col gap-8">
        <!-- GENRES -->
        <div>
          <div
            v-if="pending && !country"
            class="grid grid-cols-1 gap-x-7 gap-y-3 md:grid-cols-2"
          >
            <USkeleton
              v-for="i in 8"
              :key="i"
              class="h-14 rounded-md bg-surface-2"
            />
          </div>

          <CountryGenreList
            v-else-if="genres.length"
            :genres="genres"
            :country-name="country?.name ?? ''"
          />

          <UAlert
            v-else
            color="neutral"
            variant="soft"
            title="No genres documented yet"
            :description="country
              ? `No genres have been returned for ${country.name} yet.`
              : 'No genre data has been returned yet.'"
          />
        </div>

        <!-- CONTRIBUTORS -->
        <CountryContributorsCard
          v-if="contributors.length"
          :contributors="contributors"
          class="w-full max-w-sm"
        />
      </div>
    </section>
  </div>
</template>
