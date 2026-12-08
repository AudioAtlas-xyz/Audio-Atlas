<script setup lang="ts">
import { computed } from 'vue'
import { genrePath } from '~/utils/genreSlug'

/**
 * The site-wide player, mounted once in the layout so it keeps playing across
 * pages. Nothing is requested from YouTube until a visitor presses play. The
 * embed URL is built from the bare video ID (validated server-side by
 * YouTubeVideo), never from stored input.
 *
 * The video stays at least 200 px tall, as YouTube's embed rules require.
 */
const { current, queue, source, panelOpen, next, stop } = useNowPlaying()

const embedUrl = computed(() =>
  current.value?.exampleSongYoutubeId
    ? `https://www.youtube-nocookie.com/embed/${current.value.exampleSongYoutubeId}?autoplay=1&rel=0`
    : undefined
)

// Keeps the end of every page reachable while the player covers the bottom of
// the screen: the body gets room for it (see the unscoped style below).
useHead({ bodyAttrs: { class: computed(() => (current.value ? 'has-player' : '')) } })
</script>

<template>
  <section
    v-if="current"
    class="player"
    :class="{ 'player--top': panelOpen }"
    aria-label="Now playing"
    aria-live="polite"
  >
    <header class="player__bar">
      <div class="min-w-0">
        <p class="player__label">
          Now playing<template v-if="source">
            · {{ source }}
          </template>
        </p>
        <NuxtLink
          :to="genrePath(current)"
          class="player__title"
        >
          {{ current.name }}
        </NuxtLink>
      </div>
      <div class="flex shrink-0 items-center gap-1">
        <UButton
          v-if="queue.length > 1"
          icon="i-lucide-skip-forward"
          variant="ghost"
          color="neutral"
          size="sm"
          aria-label="Play another genre"
          @click="next"
        />
        <UButton
          icon="i-heroicons-x-mark"
          variant="ghost"
          color="neutral"
          size="sm"
          aria-label="Stop playing"
          @click="stop"
        />
      </div>
    </header>
    <div class="player__video">
      <iframe
        :key="current.exampleSongYoutubeId ?? ''"
        :src="embedUrl"
        :title="`Example song for ${current.name}`"
        allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
        referrerpolicy="strict-origin-when-cross-origin"
        allowfullscreen
      />
    </div>
  </section>
</template>

<style scoped>
.player {
  position: fixed;
  left: 1.5rem;
  bottom: 3.25rem;
  z-index: 130;
  width: 360px;
  overflow: hidden;
  border: 1px solid var(--color-border-light);
  border-radius: var(--radius-md);
  background: var(--color-surface);
  box-shadow: 0 12px 32px color-mix(in srgb, var(--color-shell) 70%, transparent);
}

.player__bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  padding: 0.5rem 0.5rem 0.5rem 0.85rem;
  border-bottom: 1px solid var(--color-border);
}

.player__label {
  font-size: 0.75rem;
  color: var(--color-meta);
}

.player__title {
  display: block;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 0.95rem;
  font-weight: 500;
  color: var(--color-ink);
  text-decoration: none;
}

.player__title:hover {
  color: var(--color-aurora);
}

.player__video {
  position: relative;
  aspect-ratio: 16 / 9;
  background: var(--color-surface-2);
}

.player__video iframe {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  border: 0;
}

/* Phones: full width along the bottom, or under the header while the
   country sheet takes the bottom of the screen. */
@media (max-width: 640px) {
  .player {
    left: 0;
    right: 0;
    /* Sits on the fixed footer (36 px) rather than over its links. */
    bottom: 2.25rem;
    width: auto;
    border-radius: var(--radius-md) var(--radius-md) 0 0;
  }

  .player--top {
    top: 3.5rem;
    bottom: auto;
    border-top: 0;
    border-radius: 0 0 var(--radius-md) var(--radius-md);
  }
}
</style>

<style>
body.has-player {
  padding-bottom: calc(202px + 7rem);
}

@media (max-width: 640px) {
  body.has-player {
    padding-bottom: calc(56.25vw + 4rem);
  }
}
</style>
