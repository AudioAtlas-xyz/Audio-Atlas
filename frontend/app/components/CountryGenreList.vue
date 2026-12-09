<script setup lang="ts">
import { computed, ref } from 'vue'
import { genrePath } from '~/utils/genreSlug'
import { firstSentence } from '~/utils/genreSummary'
import { useNowPlaying } from '~/composables/useNowPlaying'
import type { NestedGenre } from '~/types/nestedgenre'

/**
 * A country's genres as a compact index: one row per genre with its start
 * year and a one-line summary. The whole row opens the genre; play sits
 * beside the link, not inside it (a button nested in an <a> is invalid and
 * would also navigate). Long lists get a filter and a sort.
 */
const props = defineProps<{
  genres: NestedGenre[]
  countryName: string
}>()

/** Below this many genres the filter and sort are more clutter than help. */
const FILTER_FROM = 12

const query = ref('')
const sort = ref<'name' | 'year'>('name')

const showTools = computed(() => props.genres.length >= FILTER_FROM)

const rows = computed(() => {
  const q = query.value.trim().toLocaleLowerCase()
  const list = props.genres.filter(g =>
    !q
    || g.name.toLocaleLowerCase().includes(q)
    || (g.aliases ?? []).some(a => a.toLocaleLowerCase().includes(q))
  )
  const byName = (a: NestedGenre, b: NestedGenre) => a.name.localeCompare(b.name)
  return sort.value === 'name'
    ? list.sort(byName)
    // Genres without a year go last, in name order.
    : list.sort((a, b) => (a.startYear ?? Infinity) - (b.startYear ?? Infinity) || byName(a, b))
})

const nowPlaying = useNowPlaying()
const playable = computed(() => props.genres.filter(g => g.exampleSongYoutubeId))
const play = (genreId: string) => nowPlaying.play(playable.value, genreId, props.countryName)
</script>

<template>
  <div>
    <div
      v-if="showTools"
      class="mb-3 flex items-center gap-2"
    >
      <UInput
        v-model="query"
        type="search"
        icon="i-lucide-search"
        :placeholder="`Filter ${genres.length} genres`"
        aria-label="Filter genres"
        class="min-w-0 flex-1 sm:max-w-64"
      />
      <UButton
        color="neutral"
        variant="outline"
        :icon="sort === 'name' ? 'i-lucide-arrow-down-a-z' : 'i-lucide-calendar'"
        :aria-label="sort === 'name' ? 'Sorted A to Z. Sort oldest first' : 'Sorted oldest first. Sort A to Z'"
        @click="sort = sort === 'name' ? 'year' : 'name'"
      >
        {{ sort === 'name' ? 'A to Z' : 'Oldest first' }}
      </UButton>
    </div>

    <ul
      v-if="rows.length"
      class="grid grid-cols-1 gap-x-7 md:grid-cols-2"
      data-test="genre-list"
    >
      <li
        v-for="genre in rows"
        :key="genre.id"
        class="relative min-w-0 border-b border-border"
        data-test="genre-row"
      >
        <NuxtLink
          :to="genrePath(genre)"
          class="group block rounded-sm py-3 pl-2 transition-colors hover:bg-surface-2"
          :class="genre.exampleSongYoutubeId ? 'pr-24' : 'pr-14'"
        >
          <span class="flex items-baseline gap-2">
            <span class="font-display text-lg leading-tight text-space-50 group-hover:text-accent-soft">
              {{ genre.name }}
            </span>
            <span
              v-if="genre.startYear"
              class="shrink-0 text-xs text-meta"
            >
              {{ genre.startYear }}
            </span>
          </span>
          <span
            v-if="genre.description"
            class="mt-0.5 block truncate text-[13px] text-meta"
          >
            {{ firstSentence(genre.description) }}
          </span>
        </NuxtLink>
        <div class="absolute right-1 top-1/2 flex -translate-y-1/2 items-center gap-1">
          <UButton
            v-if="genre.exampleSongYoutubeId"
            :icon="nowPlaying.currentId.value === genre.id ? 'i-lucide-audio-lines' : 'i-lucide-play'"
            color="neutral"
            variant="outline"
            size="sm"
            class="rounded-full"
            :aria-label="`Play ${genre.name}`"
            :aria-pressed="nowPlaying.currentId.value === genre.id"
            @click="play(genre.id)"
          />
          <SaveGenreButton :genre="genre" />
        </div>
      </li>
    </ul>

    <p
      v-else
      class="py-4 text-sm text-meta"
    >
      No genre from {{ countryName }} matches “{{ query }}”.
    </p>
  </div>
</template>
