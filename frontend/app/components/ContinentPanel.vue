<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useApi } from '@/composables/useApi'
import { useGroupings } from '~/composables/useGroupings'
import { groupingPath } from '~/utils/geography'
import type { Genre } from '~/types/genre'

/**
 * A continent beside the globe, opened from the continent chips: its regions,
 * the countries in it that have genres (each opens its own panel), one-click
 * listening and a link to the full continent page.
 *
 * Laid out like the country panel: a side panel on wider screens, a sheet over
 * the lower part of the screen on phones, no overlay, and the globe stays live.
 */
const props = defineProps<{
  continent: string
  countries: Array<{ id: string, name: string, isoCode?: string, continent?: string }>
}>()

const emit = defineEmits<{
  (e: 'close'): void
  (e: 'select-country', iso: string): void
}>()

const { api } = useApi()
const { data: groupings } = useGroupings()

const genres = ref<Genre[]>([])
const pending = ref(false)
const error = ref(false)

const load = async () => {
  pending.value = true
  error.value = false
  try {
    genres.value = await api<Genre[]>(`/genres/browse/${encodeURIComponent(props.continent)}`)
  } catch {
    genres.value = []
    error.value = true
  } finally {
    pending.value = false
  }
}
watch(() => props.continent, load, { immediate: true })

const grouping = computed(() => groupings.value.find(g => g.continent === props.continent))
const regions = computed(() =>
  (grouping.value?.regions ?? []).filter(r => r.genreCount > 0 && r.region !== props.continent)
)

/** Countries in this continent with at least one genre, most genres first. */
const countryList = computed(() => {
  const counts = new Map<string, number>()
  for (const g of genres.value) {
    for (const c of g.countries ?? []) counts.set(c.id, (counts.get(c.id) ?? 0) + 1)
  }
  return props.countries
    .filter(c => c.continent === props.continent && c.isoCode && counts.has(c.id))
    .map(c => ({ name: c.name, iso: c.isoCode!, genreCount: counts.get(c.id)! }))
    .sort((a, b) => b.genreCount - a.genreCount || a.name.localeCompare(b.name))
})

const pagePath = computed(() => groupingPath(props.continent))

/** "Listen" plays a random genre from the whole continent; skip moves on. */
const nowPlaying = useNowPlaying()
const playable = computed(() => genres.value.filter(g => g.exampleSongYoutubeId))
const play = () => nowPlaying.play(playable.value, null, props.continent)

// The player moves out of the sheet's way on phones while a panel is open.
onMounted(() => {
  nowPlaying.panelOpen.value = true
})
onBeforeUnmount(() => {
  nowPlaying.panelOpen.value = false
})

const isPhone = ref(false)
let phoneQuery: MediaQueryList | null = null
const syncPhone = () => {
  isPhone.value = phoneQuery?.matches === true
}
const onKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape') emit('close')
}
onMounted(() => {
  phoneQuery = window.matchMedia('(max-width: 640px)')
  syncPhone()
  phoneQuery.addEventListener('change', syncPhone)
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => {
  phoneQuery?.removeEventListener('change', syncPhone)
  window.removeEventListener('keydown', onKeydown)
})
</script>

<template>
  <USlideover
    :open="true"
    :close="false"
    :side="isPhone ? 'bottom' : 'right'"
    :overlay="false"
    :modal="false"
    :dismissible="false"
    :content="{ onOpenAutoFocus: (e: Event) => e.preventDefault() }"
    :ui="{
      content: isPhone
        ? 'z-[121] max-h-[62dvh] rounded-t-2xl border-t border-border bg-bg text-space-50 shadow-2xl shadow-black/50'
        : 'z-[121] border-l border-border bg-bg text-space-50 shadow-2xl shadow-black/40',
      body: 'p-0 bg-bg text-space-50'
    }"
    @update:open="(value) => !value && emit('close')"
  >
    <template #body>
      <div class="min-h-full bg-bg pb-20 text-space-50">
        <div
          v-if="isPhone"
          class="flex justify-center pt-2"
          aria-hidden="true"
        >
          <span class="h-1 w-10 rounded-full bg-space-700" />
        </div>

        <div class="space-y-6 p-6">
          <section class="space-y-3">
            <div class="flex items-start justify-between gap-4">
              <div>
                <p class="font-mono text-[10px] uppercase tracking-[0.15em] text-meta">
                  Continent
                </p>
                <NuxtLink
                  :to="pagePath"
                  class="font-display text-3xl text-space-50 transition hover:text-aurora"
                >
                  {{ continent }}
                </NuxtLink>
              </div>
              <UButton
                icon="i-heroicons-x-mark"
                variant="ghost"
                color="primary"
                :aria-label="`Close ${continent} panel`"
                @click="emit('close')"
              />
            </div>

            <p
              v-if="!pending && !error"
              class="text-sm text-label"
            >
              {{ genres.length }} {{ genres.length === 1 ? 'genre' : 'genres' }} documented
              from {{ countryList.length }} {{ countryList.length === 1 ? 'country' : 'countries' }}
            </p>

            <UButton
              v-if="playable.length"
              icon="i-lucide-play"
              color="primary"
              class="text-on-aurora"
              @click="play"
            >
              Listen to {{ continent }}
            </UButton>
          </section>

          <section
            v-if="regions.length"
            class="space-y-2"
          >
            <h3 class="font-mono text-[10px] uppercase tracking-[0.15em] text-meta">
              Regions
            </h3>
            <ul class="flex flex-wrap gap-2">
              <li
                v-for="r in regions"
                :key="r.region"
              >
                <NuxtLink
                  :to="groupingPath(r.region)"
                  class="group inline-flex items-center gap-1.5 rounded-md border border-border bg-surface-2 px-3 py-1.5 text-xs text-label transition-colors hover:border-aurora hover:text-aurora"
                >
                  {{ r.region }}
                  <span class="font-mono text-meta group-hover:text-aurora">{{ r.genreCount }}</span>
                </NuxtLink>
              </li>
            </ul>
          </section>

          <section class="space-y-2">
            <h3 class="font-mono text-[10px] uppercase tracking-[0.15em] text-meta">
              Countries
            </h3>

            <div
              v-if="pending"
              class="space-y-2"
            >
              <USkeleton
                v-for="i in 6"
                :key="i"
                class="h-9 w-full rounded-md bg-surface-2"
              />
            </div>

            <UAlert
              v-else-if="error"
              color="error"
              variant="soft"
              title="Could not load this continent"
              description="Try again in a moment, or open the continent page."
            />

            <ul
              v-else
              class="divide-y divide-border rounded-md border border-border bg-surface"
            >
              <li
                v-for="c in countryList"
                :key="c.iso"
              >
                <button
                  type="button"
                  class="flex w-full items-center justify-between gap-3 px-4 py-2.5 text-left text-sm text-space-50 transition-colors hover:bg-surface-2 hover:text-aurora"
                  @click="emit('select-country', c.iso)"
                >
                  {{ c.name }}
                  <span class="font-mono text-xs text-meta">
                    {{ c.genreCount }} {{ c.genreCount === 1 ? 'genre' : 'genres' }}
                  </span>
                </button>
              </li>
            </ul>
          </section>
        </div>

        <div class="absolute bottom-0 left-0 right-0 z-10 border-t border-border bg-bg p-4">
          <NuxtLink
            :to="pagePath"
            class="block"
          >
            <UButton
              block
              color="secondary"
              class="w-full bg-aurora text-bg"
            >
              Open {{ continent }} page →
            </UButton>
          </NuxtLink>
        </div>
      </div>
    </template>
  </USlideover>
</template>
