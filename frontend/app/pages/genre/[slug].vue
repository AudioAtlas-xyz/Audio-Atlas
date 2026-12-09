<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRoute, useAsyncData, useApi, createError, navigateTo } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { useSlugResolver } from '~/composables/useSlugResolver'
import { countryPath, genrePath } from '~/utils/genreSlug'
import { geographyTrail } from '~/utils/geography'
import { SITE_URL, hasIndexableDescription, listNames, sameAsLinks, toMetaDescription } from '~/utils/seo'
import type { Genre } from '~/types/genre'
import SourceList from '~/components/SourceList.vue'
import { useAuth } from '~/composables/useAuth'

const route = useRoute()
const { api } = useApi()
const { resolveGenreId } = useSlugResolver()

const slug = computed(() => String(route.params.slug ?? '').toLowerCase())

/**
 * Fetch data. Each page is prerendered with its genre baked in, so search
 * engines get the full content without running JavaScript. `null` means the
 * slug matches no genre.
 */
const { data, pending, error, refresh } = await useAsyncData<Genre | null>(
  () => `genre-page-${slug.value}`,
  async () => {
    const id = await resolveGenreId(slug.value)
    if (!id) return null
    return api<Genre>(`/genres/${id}`)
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
  throw createError({ statusCode: 502, statusMessage: `Could not load genre "${slug.value}": ${error.value.message}`, fatal: true })
}

// The prerendered copy is a snapshot from the last build. Re-read the live
// genre so curator edits show without a redeploy, and move a renamed genre to
// its new address.
onMounted(async () => {
  await refresh()
  const g = data.value
  if (g && genrePath(g) !== decodeURIComponent(route.path).replace(/\/+$/, '')) {
    await navigateTo(genrePath(g), { replace: true })
  }
})

/**
 * Derived state
 */
const genre = computed(() => data.value)
const notFound = computed(() => !pending.value && !error.value && !genre.value)

const pageDescription = computed(() =>
  genre.value?.description?.trim()
    ? genre.value.description
    : 'Genre context from the Audio Atlas API will appear here once the backend payload is wired up.'
)

const name = computed(() => genre.value?.name)
const isSensitive = computed(() => genre.value?.isSensitive ?? false)
const sensitivityDescription = computed(() => genre.value?.sensitiveDescription)

const countries = computed(() => genre.value?.countries ?? [])
const contributors = computed(() => genre.value?.contributors ?? [])
const sources = computed(() => genre.value?.sources ?? [])
const exampleSongYoutubeId = computed(() => genre.value?.exampleSongYoutubeId ?? null)
const instruments = computed(() => genre.value?.instruments ?? [])

const parentGenres = computed(() => genre.value?.parentGenres ?? [])
const similarGenres = computed(() => genre.value?.similarGenres ?? [])
const subGenres = computed(() => genre.value?.subGenres ?? [])

/**
 * Country badges
 */
const countryBadges = computed(() =>
  countries.value.map(c => ({ label: c.name, to: countryPath(c) }))
)

/**
 * Breadcrumbs: Explore > continent > region > country > genre, as far as the
 * genre's countries share them. A genre from one country gets the full trail;
 * one from several West African countries stops at the region.
 */
const trail = computed(() => geographyTrail(countries.value, countryPath))

const breadcrumbItems = computed(() =>
  [
    { label: 'Explore', to: '/' },
    ...trail.value,
    genre.value?.name
      ? { label: genre.value.name, to: genrePath(genre.value), active: true }
      : null
  ].filter(Boolean) as Array<{ label: string, to: string, active?: boolean }>
)

/**
 * Search metadata. Genres without enough descriptive text are served with
 * `noindex, follow` until they are enriched (see MIN_INDEXABLE_DESCRIPTION_LENGTH).
 * The noindex is in the prerendered HTML, which also keeps those pages out of
 * sitemap.xml: the sitemap module drops any prerendered page marked noindex.
 */
const seoDescription = computed(() => {
  const g = genre.value
  if (!g) return 'Explore the world\'s music genres on Audio Atlas: origins, related genres, instruments and example songs.'
  if (g.description?.trim()) return toMetaDescription(g.description)
  const where = listNames(countries.value.map(c => c.name))
  return toMetaDescription(`${g.name} is a music genre${where ? ` from ${where}` : ''}. Explore its origins, related genres, instruments and sources on Audio Atlas.`)
})

useContentPageSeo(() => {
  const g = genre.value
  const path = g ? genrePath(g) : `/genre/${slug.value}`
  const aliasNames = (g?.aliases ?? []).map(a => a.alias).filter(Boolean)
  const sameAs = sameAsLinks(sources.value.map(s => s.sourceLink))
  return {
    title: g?.name ? `${g.name} music genre` : 'Genre not found',
    description: seoDescription.value,
    indexable: !!g && hasIndexableDescription(g.description),
    // The URL itself names the genre, so the canonical is always safe to emit.
    entityLoaded: true,
    pageType: 'ItemPage',
    breadcrumbs: g ? [...trail.value.map(t => ({ name: t.label, path: t.to })), { name: g.name, path }] : [],
    about: g
      ? {
          '@type': 'DefinedTerm',
          'name': g.name,
          ...(g.description?.trim() ? { description: toMetaDescription(g.description, 500) } : {}),
          ...(aliasNames.length ? { alternateName: aliasNames } : {}),
          ...(sameAs.length ? { sameAs } : {}),
          'inDefinedTermSet': { '@type': 'DefinedTermSet', 'name': 'Audio Atlas music genres', 'url': `${SITE_URL}/` },
          'url': `${SITE_URL}${path}`
        }
      : undefined
  }
})

const { user } = useAuth()
const canSuggest = computed(() =>
  !!user.value && !user.value.roles?.includes('Banned')
)
const suggestHref = computed(() =>
  genre.value ? `/submission-suggest?genreId=${genre.value.id}` : null
)
</script>

<template>
  <div class="bg-bg text-space-50">
    <UContainer class="px-0 sm:px-0">
      <!-- HERO -->
      <section class="border-b border-border bg-bg">
        <div class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:py-10">
          <!-- LOADING -->
          <div
            v-if="pending && !genre"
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
          <!-- translate-x lines HeroSection up with GenreInfo component -->
          <HeroSection
            v-else-if="genre"
            class="lg:translate-x-[2.25rem]"
            :bread-crumb-items="breadcrumbItems"
            :badges="countryBadges"
            :name="name || ''"
          >
            <template #actions>
              <SaveGenreButton
                variant="full"
                :genre="{ id: genre.id, name: genre.name }"
              />
            </template>
          </HeroSection>

          <!-- ERROR -->
          <UAlert
            v-else-if="error"
            color="error"
            variant="soft"
            title="Could not load genre data"
            :description="error?.message || 'Unknown error'"
          />

          <!-- NOT FOUND -->
          <UAlert
            v-else-if="notFound"
            color="warning"
            variant="soft"
            title="Genre not found"
            description="No genre in the atlas has this address. It may have been renamed or merged into another genre; try searching for it."
          />
        </div>
      </section>

      <!-- CONTENT -->
      <section class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:py-10">
        <div class="grid gap-8 lg:grid-cols-[minmax(0,1fr)_300px] lg:items-start">
          <GenreInfo
            :is-sensitive="isSensitive"
            :sensitivity-description="sensitivityDescription"
            :page-description="pageDescription"
            :similar-genres="similarGenres"
            :sub-genres="subGenres"
            :parent-genres="parentGenres"
          />

          <div class="flex flex-col gap-8">
            <CountryContributorsCard
              v-if="contributors.length"
              :contributors="contributors"
            />
            <ExampleSong
              :video-id="exampleSongYoutubeId"
              :genre-name="name"
              :suggest-href="canSuggest ? suggestHref : null"
            />
            <SourceList :sources="sources" />
            <InstrumentList
              v-if="instruments.length"
              :instruments="instruments"
            />

            <NuxtLink
              v-if="canSuggest && suggestHref"
              :to="suggestHref"
            >
              <UButton
                block
                class="justify-center gap-2 font-semibold"
                style="background-color: var(--color-aurora); color: var(--color-on-aurora); border: none;"
              >
                <UIcon
                  name="i-lucide-pencil"
                  class="w-4 h-4"
                />
                Suggest an edit
              </UButton>
            </NuxtLink>
          </div>
        </div>
      </section>
    </UContainer>
  </div>
</template>
