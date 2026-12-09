<script setup lang="ts">
import { countryPath, genrePath } from '~/utils/genreSlug'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Country } from '~/types/country'
import { useApi } from '@/composables/useApi'

const props = defineProps<{
  countryId: string
  open: boolean
}>()

const emit = defineEmits(['close'])

const { api } = useApi()

const data = ref<Country | null>(null)

// Before the country loads only its id is known; the old address forwards.
const countryPageHref = computed(() =>
  data.value ? countryPath(data.value) : `/CountryPage?countryId=${props.countryId}`
)
const pending = ref(false)
const error = ref<Error | null>(null)


const loadCountry = async () => {
  if (!props.countryId || !props.open) return

  pending.value = true
  error.value = null

  try {
    data.value = await api<Country>(`/countries/${props.countryId}`)
  } catch (caughtError: any) {
    data.value = null
    error.value =
      caughtError instanceof Error
        ? caughtError
        : new Error('Error loading country details.')
  } finally {
    pending.value = false
  }
}

watch(
  () => [props.open, props.countryId] as const,
  ([open, countryId]) => {
    if (open && countryId) {
      loadCountry()
    }
  },
  { immediate: true }
)

/**
 * One-click listening. "Listen" starts a random genre that has an example song;
 * skip moves through the rest in that shuffled order. Reset when the country
 * changes so a song never keeps playing under another country's name.
 */
const playable = computed(() => (data.value?.genres ?? []).filter(g => g.exampleSongYoutubeId))

// Playback is site-wide (PlayerBar in the layout): it carries on when this
// panel closes or another country is picked.
const nowPlaying = useNowPlaying()
const nowPlayingId = nowPlaying.currentId

const play = (genreId?: string) => {
  nowPlaying.play(playable.value, genreId ?? null, data.value?.name ?? null)
}

watch(() => props.open, (open) => {
  nowPlaying.panelOpen.value = open
}, { immediate: true })
onBeforeUnmount(() => {
  nowPlaying.panelOpen.value = false
})

/**
 * The globe stays visible and live beside the panel (a sheet over the lower
 * part of the screen on phones): no overlay, no focus trap, and clicking the
 * globe picks another country instead of closing the panel. The site-wide
 * player stays usable too. Escape and the close button still close it.
 */
const isPhone = ref(false)
let phoneQuery: MediaQueryList | null = null
const syncPhone = () => {
  isPhone.value = phoneQuery?.matches === true
}
onMounted(() => {
  phoneQuery = window.matchMedia('(max-width: 640px)')
  syncPhone()
  phoneQuery.addEventListener('change', syncPhone)
})
onBeforeUnmount(() => phoneQuery?.removeEventListener('change', syncPhone))

const onKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape' && props.open) emit('close')
}
onMounted(() => {
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKeydown)
})

const errorMessage = computed(() => {
  if (!error.value) return ''
  return error.value.message || 'Error loading country details.'
})
</script>

<template>
  <USlideover
    :open="open"
    :close="false"
    :side="isPhone ? 'bottom' : 'right'"
    :overlay="false"
    :modal="false"
    :dismissible="false"
    :ui="{
      content: isPhone
        ? 'z-[121] max-h-[62dvh] rounded-t-2xl border-t border-border bg-bg text-space-50 shadow-2xl shadow-black/50'
        : 'z-[121] border-l border-border bg-bg text-space-50 shadow-2xl shadow-black/40',
      body: 'p-0 bg-bg text-space-50'
    }"
    @update:open="(value) => !value && emit('close')"
  >
    <template #body>
      <div class="min-h-full bg-bg text-space-50">
        <SheetHandle
          v-if="isPhone"
          @close="emit('close')"
        />
      <!--  <div class="flex items-center justify-between border-b border-border bg-surface px-6 py-4">-->

        <!--</div>-->

        <div class="space-y-6 p-6">
          <div v-if="pending" class="space-y-4">
            <USkeleton class="h-9 w-40 rounded-md bg-surface-2" />
            <USkeleton class="h-20 w-full rounded-md bg-surface-2" />
            <USkeleton class="h-6 w-24 rounded-md bg-surface-2" />
            <USkeleton class="h-32 w-full rounded-md bg-surface-2" />
          </div>

          <UAlert
            v-else-if="error"
            color="error"
            variant="soft"
            title="Could not load country data"
            :description="errorMessage"
          />

          <div v-else-if="data" class="space-y-6">
            <section class="space-y-3">
              <div class="flex items-start justify-between gap-4">
                <NuxtLink :to="countryPageHref" class="text-3xl font-bold text-space-50 transition hover:text-aurora">
                  {{ data.name }}
                </NuxtLink>
                <UButton
                  v-if="!isPhone"
                  icon="i-lucide-x"
                  variant="ghost"
                  color="primary"
                  aria-label="Close country panel"
                  @click="emit('close')"
                />
              </div>
              <div v-if="data.region || data.continent" class="flex flex-wrap gap-2">
                <NuxtLink
                  v-if="data.region"
                  :to="`/browse/${encodeURIComponent(data.region)}`"
                  class="transition-opacity hover:opacity-70"
                >
                  <UBadge variant="subtle" color="neutral" class="bg-black border-white text-white">
                    {{ data.region }}
                  </UBadge>
                </NuxtLink>
                <NuxtLink
                  v-if="data.continent"
                  :to="`/browse/${encodeURIComponent(data.continent)}`"
                  class="transition-opacity hover:opacity-70"
                >
                  <UBadge variant="subtle" color="neutral" class="bg-black border-white text-white">
                    {{ data.continent }}
                  </UBadge>
                </NuxtLink>
              </div>
              <p class="text-sm leading-6 text-label">
                {{ data.description || 'No description has been added for this country yet.' }}
              </p>

              <div v-if="playable.length">
                <UButton
                  icon="i-lucide-play"
                  color="primary"
                  class="text-on-aurora"
                  @click="play()"
                >
                  Listen to {{ data.name }}
                </UButton>
              </div>


            </section>

            <section class="space-y-3">
              <div class="flex items-center justify-between">
                <h4 class="text-lg font-semibold text-space-50">
                  Genres
                </h4>
                <span class="text-xs text-meta">
                  {{ data.genres?.length ?? 0 }} total
                </span>
              </div>

              <UAlert
                v-if="!data.genres?.length"
                color="neutral"
                variant="soft"
                title="No genres yet"
                description="No genres have been added for this country yet."
              />

              <div v-else class="grid gap-3">
                <div
                  v-for="genre in data.genres"
                  :key="genre.id"
                  class="relative"
                >
                  <!-- Play sits beside the link, not inside it: a button nested
                       in an <a> is invalid and would also navigate. -->
                  <div class="absolute right-2 top-2 z-[1] flex items-center">
                    <UButton
                      v-if="genre.exampleSongYoutubeId"
                      :icon="nowPlayingId === genre.id ? 'i-lucide-audio-lines' : 'i-lucide-play'"
                      variant="ghost"
                      color="primary"
                      size="sm"
                      :aria-label="`Play ${genre.name}`"
                      :aria-pressed="nowPlayingId === genre.id"
                      @click="play(genre.id)"
                    />
                    <SaveGenreButton :genre="genre" />
                  </div>
                  <NuxtLink
                    :to="genrePath(genre)"
                    class="block transition-all duration-200 hover:-translate-y-0.5 hover:border-accent-soft"
                  >
                    <!-- Hover keeps light text: teal on the dim-teal hover background
                         is 3.95:1, below AA. space-50 on the same background is 5.71:1. -->
                    <UCard class="border border-border bg-surface shadow-none transition-all duration-200 hover:border-aurora hover:text-space-50 hover:bg-aurora-dim">
                      <div class="space-y-2">
                        <h5 class="pr-20 text-base font-semibold text-space-50">
                          {{ genre.name }}
                        </h5>
                        <p
                          v-if="genre.description"
                          class="text-sm leading-6 text-label"
                        >
                          {{ genre.description }}
                        </p>
                      </div>
                    </UCard>
                  </NuxtLink>
                </div>
              </div>
            </section>
          </div>
          <div class="absolute bottom-0 left-0 right-0 z-10 p-4 bg-bg border-t border-border">
            <NuxtLink :to="countryPageHref" class="block">
              <UButton
                block
                color="secondary"
                class="w-full bg-aurora text-bg"
              >
                Open Country Page →
              </UButton>
            </NuxtLink>
          </div>
        </div>
      </div>
    </template>
  </USlideover>
</template>
