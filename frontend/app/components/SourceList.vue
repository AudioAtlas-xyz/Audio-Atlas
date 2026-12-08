<script setup lang="ts">
import { computed } from 'vue'
import type { GenreSource } from '~/types/genre'

/**
 * Props: list of sources related to a genre
 */
const props = defineProps<{
  sources: GenreSource[]
}>()

// Strip protocol + leading www., fall back to raw string if it can't parse.
function getHost(link: string): string {
  try {
    const url = new URL(link)
    return url.host.replace(/^www\./, '')
  } catch {
    return link
  }
}

// First 5 sources with host label pre-computed.
const sourceRows = computed(() =>
  props.sources.slice(0, 5).map(source => ({
    ...source,
    hostLabel: getHost(source.sourceLink)
  }))
)
</script>

<template>
  <!-- Card container -->
  <UCard
    class="border border-border bg-surface shadow-none"
    :ui="{
      header: 'border-b border-border bg-surface-2 px-4 py-3',
      body: 'px-0 py-0',
      footer: 'hidden'
    }"
  >
    <!-- Header -->
    <template #header>
      <div class="flex items-center justify-between">
        <p class="text-sm text-space-50">
          Sources
        </p>
        <p class="font-mono text-[11px] text-meta">
          {{ props.sources.length }}
        </p>
      </div>
    </template>

    <!-- Source list -->
    <div v-if="sourceRows.length" class="divide-y divide-border">
      <div
        v-for="(source, index) in sourceRows"
        :key="index"
        class="flex items-start gap-3 px-4 py-3"
      >
        <div class="min-w-0 flex-1">
          <!-- Show host only; full URL is on :to and in the title attr. -->
          <ULink
            :to="source.sourceLink"
            :title="source.sourceLink"
            target="_blank"
            rel="noreferrer"
            class="block truncate font-mono text-[11px] leading-snug tracking-[0.12em] text-aurora hover:text-aurora"
          >
            {{ source.hostLabel }}
          </ULink>
        </div>
      </div>
    </div>

    <!-- Empty state -->
    <div v-else class="px-4 py-5 text-sm text-label">
      Sources will appear here if available.
    </div>
  </UCard>
</template>

<style module>
/**
 * Legacy styles (currently unused in template)
 * Can be removed if not referenced elsewhere
 */
.sourcelist {
  width: 100%;
  position: relative;
  border-radius: 6px;
  background-color: var(--color-surface);
  border: 1px solid var(--color-border);
  box-sizing: border-box;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  text-align: left;
  font-size: 9px;
  color: var(--color-meta);
  font-family: var(--font-mono);
}
</style>
