<script setup lang="ts">
import { computed } from 'vue'

/**
 * Save a genre to come back to it later ("Saved"). `full` is the labelled
 * button beside a genre page's title; `icon` is the small one on genre rows.
 */
const props = withDefaults(defineProps<{
  genre: { id: string, name: string }
  variant?: 'full' | 'icon'
}>(), { variant: 'icon' })

const saved = useSaved()
const on = computed(() => saved.isSaved(props.genre.id))
const label = computed(() => (on.value ? `Remove ${props.genre.name} from Saved` : `Save ${props.genre.name}`))
</script>

<template>
  <UButton
    v-if="variant === 'full'"
    :icon="on ? 'i-lucide-bookmark-check' : 'i-lucide-bookmark'"
    color="neutral"
    variant="outline"
    class="save-full"
    :class="{ 'save-full--on': on }"
    :aria-pressed="on"
    :title="on ? 'Saved. Click to remove' : 'Save to come back to it later'"
    data-test="save-genre"
    @click="saved.toggle(genre)"
  >
    {{ on ? 'Saved' : 'Save' }}
  </UButton>
  <UButton
    v-else
    :icon="on ? 'i-lucide-bookmark-check' : 'i-lucide-bookmark'"
    color="neutral"
    variant="ghost"
    size="sm"
    class="save-icon"
    :class="{ 'save-icon--on': on }"
    :aria-label="label"
    :aria-pressed="on"
    :title="label"
    data-test="save-genre"
    @click="saved.toggle(genre)"
  />
</template>

<style scoped>
.save-full {
  min-height: 2.75rem;
  padding-inline: 1rem;
  font-weight: 500;
}

.save-full--on {
  border-color: var(--color-aurora);
  background: var(--color-aurora-950);
  color: var(--color-accent-soft);
}

.save-icon {
  min-width: 2.75rem;
  min-height: 2.75rem;
  justify-content: center;
  color: var(--color-meta);
}

.save-icon--on {
  color: var(--color-aurora);
}
</style>
