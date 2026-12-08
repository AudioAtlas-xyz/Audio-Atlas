<script setup lang="ts">
import { genrePath } from '~/utils/genreSlug'
import type { Genre } from '~/types/genre'

defineProps<{
  similarGenres: Genre[]
  parentGenres: Genre[]
  subGenres: Genre[]
}>()
</script>

<template>
  <div class="grid w-full gap-2 sm:grid-cols-3">
    <div
      v-for="{ label, genres } in [
        { label: 'Parent Genres', genres: parentGenres },
        { label: 'Sub Genres', genres: subGenres },
        { label: 'Similar Genres', genres: similarGenres }
      ]"
      :key="label"
      class="overflow-hidden rounded-[6px] border border-border bg-surface"
    >
      <div class="border-b border-border px-4 py-2">
        <span class="font-mono text-[0.65rem] uppercase tracking-[1.25px] text-meta">{{ label }}</span>
      </div>

      <div v-if="genres.length" class="divide-y divide-border">
        <NuxtLink
          v-for="genre in genres"
          :key="genre.id"
          :to="genrePath(genre)"
          class="block px-4 py-2.5 text-sm text-space-50 transition-colors hover:bg-surface-2 hover:text-aurora"
        >
          {{ genre.name }}
          <p v-if="genre.countries?.length" class="mt-0.5 text-[10px] text-meta">
            {{ genre.countries.map(c => c.name).join(', ') }}
          </p>
        </NuxtLink>
      </div>

      <p v-else class="px-4 py-4 text-xs text-meta">
        None
      </p>
    </div>
  </div>
</template>
