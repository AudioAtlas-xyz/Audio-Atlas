<script setup lang="ts">
import { computed } from 'vue'
import { useRoute, useAsyncData, useApi } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { hasIndexableDescription, listNames, sameAsLinks, toMetaDescription } from '~/utils/seo'
import type { Genre } from '~/types/genre'
import SourceList from '~/components/SourceList.vue'
import { useAuth } from '~/composables/useAuth'

const route = useRoute()
const { api } = useApi()

/**
 * Extract genreId safely
 */
const genreId = computed(() => {
  const raw = route.query.genreId
  return typeof raw === 'string' && raw.length > 0 ? raw : undefined
})

/**
 * Fetch data
 */
const { data, pending, error } = await useAsyncData<Genre | null>(
  () => `genre-${genreId.value ?? 'none'}`,
  async () => {
    if (!genreId.value) return null
    return api<Genre>(`/genres/${genreId.value}`)
  },
  {
    default: () => null
  }
)

/**
 * Derived state
 */
const genre = computed(() => data.value)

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
  countries.value.map(c => ({ label: c.name, to: `/CountryPage?countryId=${c.id}` }))
)

/**
 * Breadcrumbs
 */
const breadcrumbItems = computed(() =>
  [
    { label: 'Explore', to: '/' },
    genre.value?.name
      ? { label: genre.value.name, to: route.fullPath, active: true }
      : null
  ].filter(Boolean) as Array<{ label: string; to: string; active?: boolean }>
)

/**
 * Search metadata. Genres without enough descriptive text are served with
 * `noindex, follow` until they are enriched (see MIN_INDEXABLE_DESCRIPTION_LENGTH).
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
  const path = g ? `/genres?genreId=${g.id}` : '/genres'
  const aliasNames = (g?.aliases ?? []).map(a => a.alias).filter(Boolean)
  const sameAs = sameAsLinks(sources.value.map(s => s.sourceLink))
  return {
    title: g?.name ? `${g.name} music genre` : 'Genre',
    description: seoDescription.value,
    indexable: hasIndexableDescription(g?.description),
    entityLoaded: !!g,
    pageType: 'ItemPage',
    breadcrumbs: g ? [{ name: g.name, path }] : [],
    about: g
      ? {
          '@type': 'DefinedTerm',
          'name': g.name,
          ...(g.description?.trim() ? { description: toMetaDescription(g.description, 500) } : {}),
          ...(aliasNames.length ? { alternateName: aliasNames } : {}),
          ...(sameAs.length ? { sameAs } : {}),
          'inDefinedTermSet': { '@type': 'DefinedTermSet', 'name': 'Audio Atlas music genres', 'url': 'https://audioatlas.xyz/' },
          'url': `https://audioatlas.xyz${path}`
        }
      : undefined
  }
})

const { user } = useAuth()
const canSuggest = computed(() =>
  !!user.value && !user.value.roles?.includes('Banned')
)
const suggestHref = computed(() =>
  genreId.value ? `/submission-suggest?genreId=${genreId.value}` : null
)
</script>

<template>
  <div class="bg-bg text-space-50">
    <UContainer class="px-0 sm:px-0">

      <!-- HERO -->
      <section class="border-b border-border bg-bg">
        <div class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:py-10">

          <!-- LOADING -->
          <div v-if="pending" class="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px] lg:items-start">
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
          />

          <!-- ERROR -->
          <UAlert
            v-else-if="error"
            color="error"
            variant="soft"
            title="Could not load genre data"
            :description="error?.message || 'Unknown error'"
          />

          <!-- MISSING -->
          <UAlert
            v-else
            color="warning"
            variant="soft"
            title="Missing genreId"
            description="Open this page with a ?genreId=... query so the page can request genre data from the backend."
          />

        </div>
      </section>

      <!-- CONTENT -->
      <section class="mx-auto flex max-w-[1200px] flex-col gap-8 px-6 py-8 sm:px-10 lg:py-10">
        <div class="grid gap-8 lg:grid-cols-[minmax(0,1fr)_300px] lg:items-start">

          <GenreInfo
            :is-sensitive="isSensitive"
            :sensitivity-description="sensitivityDescription"
            :pageDescription="pageDescription"
            :similar-genres="similarGenres"
            :sub-genres="subGenres"
            :parent-genres="parentGenres"
          />

          <div class="flex flex-col gap-8">
            <CountryContributorsCard v-if="contributors.length" :contributors="contributors" />
            <ExampleSong
              :video-id="exampleSongYoutubeId"
              :genre-name="name"
              :suggest-href="canSuggest ? suggestHref : null"
            />
            <SourceList :sources="sources" />
            <InstrumentList v-if="instruments.length" :instruments="instruments" />

            <NuxtLink v-if="canSuggest && suggestHref" :to="suggestHref">
              <UButton
                block
                class="justify-center gap-2 font-semibold"
                style="background-color: #3de8c8; color: #02070a; border: none;"
              >
                <UIcon name="i-lucide-pencil" class="w-4 h-4" />
                Suggest an edit
              </UButton>
            </NuxtLink>
          </div>

        </div>
      </section>

    </UContainer>
  </div>
</template>
