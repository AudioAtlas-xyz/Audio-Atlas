<script setup lang="ts">
import type { Component } from 'vue'

type Variant = 'glass' | 'primary'
type Size = 'sm' | 'md'

const props = defineProps<{
  tag?: string | Component
  variant?: Variant
  size?: Size
  disabled?: boolean
}>()

const emit = defineEmits<{
  (e: 'click', event: MouseEvent): void
}>()

const handleClick = (e: MouseEvent) => {
  if (props.disabled) {
    e.preventDefault()
    return
  }
  emit('click', e)
}
</script>

<template>
  <component
    :is="props.tag || 'button'"
    class="glass-btn"
    :class="[
      props.variant || 'glass',
      props.size || 'md',
      { disabled: props.disabled }
    ]"
    :disabled="props.tag === 'button' ? props.disabled : undefined"
    :type="props.tag === 'button' ? 'button' : undefined"
    :aria-disabled="props.disabled"
    tabindex="0"
    @click="handleClick"
  >
    <slot />
  </component>
</template>

<style scoped>
.glass-btn {
  padding: 0.4rem 0.9rem;
  border: 1px solid var(--color-border-light);
  border-radius: var(--radius-md);

  background: var(--color-surface-2);
  color: var(--color-ink);

  font-weight: 500;

  cursor: pointer;
  white-space: nowrap;

  transition: all 0.2s ease;
}

.glass-btn.sm {
  font-size: 0.72rem;
  padding: 0.25rem 0.7rem;
}

.glass-btn.md {
  font-size: 0.82rem;
}

.glass-btn:hover {
  background: var(--color-surface-3);
  border-color: var(--color-space-600);
  color: var(--color-white);
}

.glass-btn:active {
  background: var(--color-surface-3);
}

.glass-btn.primary {
  background-color: var(--color-aurora);
  color: var(--color-on-aurora);
  border: none;
}

.glass-btn.primary:hover {
  background-color: var(--color-aurora-400);
}

.glass-btn.disabled,
.glass-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
  pointer-events: none;
  transform: none;
}
</style>