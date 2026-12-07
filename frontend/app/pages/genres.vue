<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useApi, navigateTo } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { genrePath } from '~/utils/genreSlug'
import type { GenreSlugEntry } from '~/utils/genreSlug'

/**
 * Old genre address (/genres?genreId=<id>), kept so existing links, bookmarks
 * and search results still work. It forwards to the genre's own page at
 * /genre/<slug>.
 *
 * Static hosting cannot redirect on a query string, so the forward happens in
 * the browser. Search engines that render the page follow it like a redirect.
 */
const route = useRoute()
const { api } = useApi()

const genreId = computed(() => {
  const raw = route.query.genreId
  return typeof raw === 'string' && raw.length > 0 ? raw : undefined
})

const failed = ref<string | null>(null)

// No canonical and no indexing for the shell itself. The noindex is added in
// the browser only: in the raw HTML it could stop search engines rendering the
// page, and then they would never see the forward to the new address.
useContentPageSeo({
  title: 'Genre',
  description: 'Explore the world\'s music genres on Audio Atlas: origins, related genres, instruments and example songs.',
  indexable: false,
  entityLoaded: false
})

async function forward(id: string | undefined) {
  if (!id) return
  failed.value = null
  try {
    const index = await $fetch<GenreSlugEntry[]>('/genre-slugs.json').catch(() => [])
    const hit = index.find(e => e.id === id)
    const target = hit ? `/genre/${hit.slug}` : genrePath(await api<{ name: string }>(`/genres/${id}`))
    await navigateTo(target, { replace: true })
  } catch (err) {
    failed.value = err instanceof Error ? err.message : 'Unknown error'
  }
}

// Watched rather than read once: while the prerendered shell hydrates, the
// router briefly reports the URL without its query string.
onMounted(() => {
  watch(genreId, forward, { immediate: true })
})
</script>

<template>
  <div class="bg-bg text-space-50">
    <section class="mx-auto max-w-[1200px] px-6 py-8 sm:px-10 lg:py-10">
      <UAlert
        v-if="failed"
        color="error"
        variant="soft"
        title="Could not load genre"
        :description="failed"
      />
      <UAlert
        v-else-if="!genreId"
        color="warning"
        variant="soft"
        title="No genre selected"
        description="Search for a genre or pick one on the globe."
      />
      <div
        v-else
        class="space-y-4"
      >
        <USkeleton class="h-14 w-64 rounded-md bg-surface-2" />
        <USkeleton class="h-20 w-full rounded-md bg-surface-2" />
      </div>
    </section>
  </div>
</template>
