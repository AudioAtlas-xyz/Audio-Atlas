<script setup lang="ts">
import { computed } from 'vue'
import { genrePath } from '~/utils/genreSlug'

/**
 * Compact player for the country panel: one click on "Listen" plays a genre's
 * example song without leaving the globe.
 *
 * Only mounted after the visitor presses a play control, so, like the facade in
 * ExampleSong.vue, nothing is requested from YouTube for visitors who never
 * listen. The embed URL is built from the bare video ID (validated server-side
 * by YouTubeVideo), never taken from stored input.
 */
const props = defineProps<{
  genre: { name: string, exampleSongYoutubeId?: string | null }
  canSkip: boolean
}>()

const emit = defineEmits<{
  (e: 'next' | 'close'): void
}>()

const embedUrl = computed(() =>
  props.genre.exampleSongYoutubeId
    ? `https://www.youtube-nocookie.com/embed/${props.genre.exampleSongYoutubeId}?autoplay=1&rel=0`
    : undefined
)
</script>

<template>
  <section
    class="overflow-hidden rounded-md border border-aurora/40 bg-surface"
    aria-live="polite"
  >
    <header class="flex items-center justify-between gap-3 border-b border-border px-3 py-2">
      <div class="min-w-0">
        <p class="font-mono text-[10px] uppercase tracking-[0.15em] text-meta">
          Now playing
        </p>
        <NuxtLink
          :to="genrePath(genre)"
          class="block truncate text-sm font-semibold text-space-50 transition-colors hover:text-aurora"
        >
          {{ genre.name }}
        </NuxtLink>
      </div>
      <div class="flex shrink-0 items-center gap-1">
        <UButton
          v-if="canSkip"
          icon="i-lucide-skip-forward"
          variant="ghost"
          color="primary"
          size="sm"
          aria-label="Play another genre from this country"
          @click="emit('next')"
        />
        <UButton
          icon="i-heroicons-x-mark"
          variant="ghost"
          color="primary"
          size="sm"
          aria-label="Stop playing"
          @click="emit('close')"
        />
      </div>
    </header>
    <div class="relative aspect-video w-full bg-surface-2">
      <iframe
        :key="genre.exampleSongYoutubeId ?? ''"
        :src="embedUrl"
        :title="`Example song for ${genre.name}`"
        class="absolute inset-0 h-full w-full"
        allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
        referrerpolicy="strict-origin-when-cross-origin"
        allowfullscreen
      />
    </div>
  </section>
</template>
