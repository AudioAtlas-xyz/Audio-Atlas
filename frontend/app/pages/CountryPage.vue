<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useApi, navigateTo } from '#imports'
import { useContentPageSeo } from '~/composables/useContentPageSeo'
import { useSlugResolver } from '~/composables/useSlugResolver'
import { countryPath } from '~/utils/genreSlug'

/**
 * Old country address (/CountryPage?countryId=<id or ISO code>), kept so
 * existing links, bookmarks and search results still work. It forwards to the
 * country's own page at /country/<slug>.
 *
 * Static hosting cannot redirect on a query string, so the forward happens in
 * the browser. Search engines that render the page follow it like a redirect.
 */
const route = useRoute()
const { api } = useApi()
const { countrySlugForId } = useSlugResolver()

const countryId = computed(() => {
  const raw = route.query.countryId
  return typeof raw === 'string' && raw.length > 0 ? raw : undefined
})

const failed = ref<string | null>(null)

// No canonical and no indexing for the shell itself. The noindex is added in
// the browser only: in the raw HTML it could stop search engines rendering the
// page, and then they would never see the forward to the new address.
useContentPageSeo({
  title: 'Country',
  description: 'Explore the music genres of countries around the world on Audio Atlas.',
  indexable: false,
  entityLoaded: false
})

async function forward(id: string | undefined) {
  if (!id) return
  failed.value = null
  try {
    const slug = await countrySlugForId(id)
    // Not in the index: an ISO code from the globe, or a country added since
    // the last build. The API accepts both.
    const target = slug ? `/country/${slug}` : countryPath(await api<{ name: string }>(`/countries/${id}`))
    await navigateTo(target, { replace: true })
  } catch (err) {
    failed.value = err instanceof Error ? err.message : 'Unknown error'
  }
}

// Watched rather than read once: while the prerendered shell hydrates, the
// router briefly reports the URL without its query string.
onMounted(() => {
  watch(countryId, forward, { immediate: true })
})
</script>

<template>
  <div class="bg-bg text-space-50">
    <section class="mx-auto max-w-[1200px] px-6 py-8 sm:px-10 lg:py-10">
      <UAlert
        v-if="failed"
        color="error"
        variant="soft"
        title="Could not load country"
        :description="failed"
      />
      <UAlert
        v-else-if="!countryId"
        color="warning"
        variant="soft"
        title="No country selected"
        description="Search for a country or pick one on the globe."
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
