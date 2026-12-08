<script setup lang="ts">
import { countryPath, genrePath } from '~/utils/genreSlug'
import { computed, nextTick, ref, watch } from 'vue'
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
const playOrder = ref<string[]>([])
const nowPlayingId = ref<string | null>(null)
const playerSlot = ref<HTMLElement | null>(null)

const nowPlaying = computed(() =>
  playable.value.find(g => g.id === nowPlayingId.value) ?? null
)

const shuffle = (ids: string[]) => {
  // Sort by a random key: no index arithmetic, and plenty for a handful of genres.
  return ids
    .map(id => ({ id, key: Math.random() }))
    .sort((x, y) => x.key - y.key)
    .map(x => x.id)
}

const play = (genreId?: string) => {
  if (!playOrder.value.length) {
    playOrder.value = shuffle(playable.value.map(g => g.id))
  }
  nowPlayingId.value = genreId ?? playOrder.value[0] ?? null
  // Play buttons further down the list would otherwise start a player the
  // visitor cannot see.
  void nextTick(() => playerSlot.value?.scrollIntoView({ behavior: 'smooth', block: 'nearest' }))
}

const playNext = () => {
  const order = playOrder.value
  if (!order.length) return
  const i = order.indexOf(nowPlayingId.value ?? '')
  nowPlayingId.value = order[(i + 1) % order.length] ?? null
}

const stopPlaying = () => {
  nowPlayingId.value = null
}

watch(() => props.countryId, () => {
  nowPlayingId.value = null
  playOrder.value = []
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
    :ui="{
      overlay: 'z-[120]',
      content: 'z-[121] border-l border-border bg-bg text-space-50 shadow-2xl shadow-black/40',
      body: 'p-0 bg-bg text-space-50'
    }"
    @update:open="(value) => !value && emit('close')"
  >
    <template #body>
      <div class="min-h-full bg-bg text-space-50">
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
                <UButton icon="i-heroicons-x-mark" variant="ghost" color="primary" @click="emit('close')" />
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

              <div
                v-if="playable.length"
                ref="playerSlot"
                class="scroll-mt-6"
              >
                <QuickPlayer
                  v-if="nowPlaying"
                  :genre="nowPlaying"
                  :can-skip="playable.length > 1"
                  @next="playNext"
                  @close="stopPlaying"
                />
                <UButton
                  v-else
                  icon="i-lucide-play"
                  color="secondary"
                  class="bg-aurora text-bg"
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
                  <UButton
                    v-if="genre.exampleSongYoutubeId"
                    :icon="nowPlayingId === genre.id ? 'i-lucide-audio-lines' : 'i-lucide-play'"
                    variant="ghost"
                    color="primary"
                    size="sm"
                    class="absolute right-3 top-3 z-[1]"
                    :aria-label="`Play ${genre.name}`"
                    :aria-pressed="nowPlayingId === genre.id"
                    @click="play(genre.id)"
                  />
                  <NuxtLink
                    :to="genrePath(genre)"
                    class="block transition-all duration-200 hover:-translate-y-0.5 hover:border-accent-soft hover:shadow-[0_0_15px_color-mix(in srgb, var(--color-accent-soft) 15%, transparent)]"
                  >
                    <!-- Hover keeps light text: teal on the dim-teal hover background
                         is 3.95:1, below AA. space-50 on the same background is 5.71:1. -->
                    <UCard class="border border-border bg-surface shadow-none transition-all duration-200 hover:border-aurora hover:text-space-50 hover:bg-aurora-dim">
                      <div class="space-y-2">
                        <h5 class="pr-8 text-base font-semibold text-space-50">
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
