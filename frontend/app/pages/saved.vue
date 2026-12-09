<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import type { SavedGenre } from '~/types/saved'
import { countryPath, genrePath } from '~/utils/genreSlug'
import { firstSentence } from '~/utils/genreSummary'
import { savedWhen, takeLastVisit } from '~/utils/savedGenres'

/**
 * The genres you saved to come back to. Signed out, they live in this
 * browser; signed in, in your account. Private either way: nothing here is
 * shown to anyone else, and the page is not indexed.
 */
useHead({ title: 'Saved · Audio Atlas', meta: [{ name: 'robots', content: 'noindex' }] })

const saved = useSaved()
const { user } = useAuth()
const { openLogin } = useUIState()
const { api } = useApi()
const nowPlaying = useNowPlaying()

const details = ref<SavedGenre[]>([])
const loading = ref(true)
const loadFailed = ref(false)

/** Saved genres with what the API knows about them, in saved order (newest first). */
const list = computed(() => {
  const byId = new Map(details.value.map(d => [d.id, d]))
  return saved.entries.value.map((e) => {
    const d = byId.get(e.id)
    return {
      id: e.id,
      name: d?.name ?? e.name,
      description: d?.description ?? null,
      exampleSongYoutubeId: d?.exampleSongYoutubeId ?? null,
      countries: d?.countries ?? [],
      savedAt: e.savedAt
    }
  })
})

const countries = computed(() => {
  const seen = new Map<string, string>()
  for (const g of list.value) for (const c of g.countries) if (c.isoCode && !seen.has(c.isoCode)) seen.set(c.isoCode, c.name)
  return [...seen].map(([isoCode, name]) => ({ isoCode, name }))
})
const playable = computed(() => list.value.filter(g => g.exampleSongYoutubeId))

const load = async () => {
  if (!saved.ready.value) return
  const ids = saved.entries.value.map(e => e.id)
  loadFailed.value = false
  try {
    if (!ids.length) details.value = []
    else if (saved.where.value === 'account') details.value = await api<SavedGenre[]>('/saved-genres')
    else {
      // Only fetch what is missing; removing a genre needs no request.
      const missing = ids.filter(id => !details.value.some(d => d.id === id))
      if (missing.length) details.value = [...details.value, ...await api<SavedGenre[]>(`/saved-genres/lookup?ids=${missing.join(',')}`)]
    }
  } catch (err) {
    console.error('[saved] could not load saved genre details:', err)
    loadFailed.value = true
  } finally {
    loading.value = false
  }
}
watch([saved.ready, () => saved.entries.value.map(e => e.id).join(','), saved.where], load, { immediate: true })

/** Genres added since the last visit to this page, in the countries of your saves. */
const fresh = ref<SavedGenre[]>([])
const lastVisit = ref<Date | null>(null)
onMounted(() => {
  try {
    lastVisit.value = takeLastVisit(window.localStorage)
  } catch {
    lastVisit.value = null
  }
})
watch([lastVisit, () => countries.value.map(c => c.isoCode).join(',')], async ([since, codes]) => {
  if (!since || !codes) return
  try {
    const found = await api<SavedGenre[]>(`/saved-genres/new?countries=${encodeURIComponent(codes)}&since=${encodeURIComponent(since.toISOString())}`)
    fresh.value = found.filter(g => !saved.isSaved(g.id))
  } catch (err) {
    // A bonus, not the page: say nothing rather than show a false "nothing new".
    console.error('[saved] could not check for new genres:', err)
  }
}, { immediate: true })

const playAll = (shuffle = false) => {
  const first = shuffle ? null : playable.value[0]?.id ?? null
  nowPlaying.play(playable.value, first, 'Your saved genres')
}
</script>

<template>
  <div class="mx-auto max-w-[1200px] px-6 pb-16 sm:px-10">
    <SavedMovedNotice
      inline
      class="mb-6"
    />

    <AccountTabs
      v-if="user"
      class="mb-8"
      :saved-count="saved.count.value"
    />

    <section class="grid items-center gap-8 lg:grid-cols-[minmax(0,1fr)_360px]">
      <div>
        <h1 class="font-display text-5xl tracking-[-0.03em] text-space-50 sm:text-[52px]">
          Saved
        </h1>
        <p
          v-if="saved.ready.value"
          class="mt-2 text-lg text-label"
        >
          <template v-if="list.length">
            {{ list.length }} genre{{ list.length === 1 ? '' : 's' }}<template v-if="countries.length">
              from {{ countries.length }} countr{{ countries.length === 1 ? 'y' : 'ies' }}
            </template>.
          </template>
          Only you can see this.
        </p>

        <div
          v-if="playable.length"
          class="mt-6 flex flex-wrap gap-2"
        >
          <UButton
            icon="i-lucide-play"
            size="lg"
            class="bg-aurora font-semibold text-on-aurora"
            @click="playAll()"
          >
            Play all {{ playable.length }}
          </UButton>
          <UButton
            v-if="playable.length > 1"
            icon="i-lucide-shuffle"
            size="lg"
            color="neutral"
            variant="outline"
            @click="playAll(true)"
          >
            Shuffle
          </UButton>
        </div>

        <div
          v-if="fresh.length"
          class="mt-6 rounded-md border border-border bg-surface p-4"
          data-test="saved-fresh"
        >
          <p class="text-sm text-meta">
            New since your last visit, in countries you saved
          </p>
          <ul class="mt-2 flex flex-wrap gap-2">
            <li
              v-for="g in fresh"
              :key="g.id"
            >
              <NuxtLink
                :to="genrePath(g)"
                class="inline-flex min-h-10 items-center rounded-full border border-border-light px-3 text-space-50 hover:border-aurora"
              >
                {{ g.name }}<span
                  v-if="g.countries[0]"
                  class="ml-1 text-meta"
                >· {{ g.countries[0].name }}</span>
              </NuxtLink>
            </li>
          </ul>
        </div>
      </div>

      <figure
        v-if="countries.length"
        class="mx-auto w-full max-w-[200px] sm:max-w-[320px]"
      >
        <SavedGlobe
          :iso-codes="countries.map(c => c.isoCode)"
          :country-names="countries.map(c => c.name)"
        />
        <figcaption class="mt-2 text-center text-sm text-meta">
          Your map: the countries of your saves.
        </figcaption>
      </figure>
    </section>

    <section class="mt-8">
      <p
        v-if="!saved.ready.value || (loading && list.length)"
        class="py-6 text-meta"
      >
        Loading your saved genres…
      </p>

      <div
        v-else-if="!list.length"
        class="rounded-md border border-border bg-surface p-6"
        data-test="saved-empty"
      >
        <p class="font-display text-2xl text-space-50">
          Nothing saved yet
        </p>
        <p class="mt-2 max-w-[60ch] text-label">
          Press the bookmark beside any genre to save it here. Saved genres stay put when you close the browser, and you can play them all in one go.
        </p>
        <NuxtLink
          to="/"
          class="mt-4 inline-flex min-h-11 items-center text-accent-soft"
        >
          Explore the globe
        </NuxtLink>
      </div>

      <template v-else>
        <UAlert
          v-if="loadFailed"
          color="warning"
          variant="soft"
          class="mb-4"
          title="Could not load the details of your saved genres"
          description="Your saves are safe. The names below are what this browser remembers; try again in a moment for the rest."
        />
        <ul data-test="saved-list">
          <li
            v-for="g in list"
            :key="g.id"
            class="grid grid-cols-[2.75rem_minmax(0,1fr)_auto] items-center gap-3 border-b border-border py-2 sm:grid-cols-[2.75rem_minmax(0,1fr)_10rem_6rem_auto]"
            data-test="saved-row"
          >
            <UButton
              v-if="g.exampleSongYoutubeId"
              :icon="nowPlaying.currentId.value === g.id ? 'i-lucide-audio-lines' : 'i-lucide-play'"
              color="neutral"
              variant="outline"
              size="sm"
              class="justify-self-center rounded-full"
              :aria-label="`Play ${g.name}`"
              :aria-pressed="nowPlaying.currentId.value === g.id"
              @click="nowPlaying.play(playable, g.id, 'Your saved genres')"
            />
            <span v-else />
            <div class="min-w-0">
              <NuxtLink
                :to="genrePath(g)"
                class="font-display text-xl text-space-50 hover:text-accent-soft"
              >
                {{ g.name }}
              </NuxtLink>
              <p
                v-if="g.description"
                class="truncate text-sm text-meta"
              >
                {{ firstSentence(g.description) }}
              </p>
              <p
                v-if="g.countries.length"
                class="text-sm text-label sm:hidden"
              >
                {{ g.countries.map(c => c.name).join(', ') }}
              </p>
            </div>
            <span class="hidden truncate text-sm text-label sm:block">
              <template
                v-for="(c, i) in g.countries"
                :key="c.isoCode"
              ><template v-if="i">, </template><NuxtLink
                :to="countryPath(c)"
                class="hover:text-accent-soft"
              >{{ c.name }}</NuxtLink></template>
            </span>
            <span class="hidden text-right text-sm text-meta sm:block">{{ savedWhen(g.savedAt) }}</span>
            <SaveGenreButton :genre="g" />
          </li>
        </ul>
      </template>

      <p
        v-if="saved.ready.value && saved.where.value === 'browser' && !user"
        class="mt-4 text-sm text-meta"
      >
        Saved on this browser. Clearing your browser data clears them too.
        <button
          type="button"
          class="text-accent-soft underline-offset-2 hover:underline"
          @click="openLogin"
        >
          Sign in to keep them on every device
        </button>
      </p>
    </section>
  </div>
</template>
