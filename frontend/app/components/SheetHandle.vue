<script setup lang="ts">
import { ref } from 'vue'

/**
 * The top of a panel when it is a sheet on phones: a grab bar and a clear
 * "Back to globe" button that stay in view while the sheet scrolls. Swiping
 * down on it closes the sheet too, as people expect of a bottom sheet.
 */
const emit = defineEmits<{ (e: 'close'): void }>()

const SWIPE_CLOSE_PX = 60
const startY = ref<number | null>(null)
const dragY = ref(0)

const onTouchStart = (event: TouchEvent) => {
  startY.value = event.touches[0]?.clientY ?? null
  dragY.value = 0
}
const onTouchMove = (event: TouchEvent) => {
  if (startY.value === null) return
  dragY.value = Math.max(0, (event.touches[0]?.clientY ?? startY.value) - startY.value)
}
const onTouchEnd = () => {
  if (dragY.value > SWIPE_CLOSE_PX) emit('close')
  startY.value = null
  dragY.value = 0
}
</script>

<template>
  <div
    class="sheet-handle"
    :style="dragY ? { transform: `translateY(${Math.min(dragY, 120) / 2}px)` } : undefined"
    @touchstart.passive="onTouchStart"
    @touchmove.passive="onTouchMove"
    @touchend="onTouchEnd"
    @touchcancel="onTouchEnd"
  >
    <span
      class="sheet-handle__bar"
      aria-hidden="true"
    />
    <button
      type="button"
      class="sheet-handle__back"
      @click="emit('close')"
    >
      <UIcon
        name="i-lucide-chevron-down"
        class="sheet-handle__icon"
      />
      Back to globe
    </button>
  </div>
</template>

<style scoped>
.sheet-handle {
  position: sticky;
  z-index: 20;
  top: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.35rem;
  padding: 0.5rem 1rem 0.6rem;
  border-bottom: 1px solid var(--color-border);
  background: var(--color-bg);
  touch-action: none;
}

.sheet-handle__bar {
  width: 2.5rem;
  height: 0.25rem;
  border-radius: 999px;
  background: var(--color-space-700);
}

.sheet-handle__back {
  display: inline-flex;
  gap: 0.35rem;
  align-items: center;
  justify-content: center;
  min-height: 2.5rem;
  padding: 0 1rem;
  border: 1px solid var(--color-border-light);
  border-radius: 999px;
  background: var(--color-surface);
  color: var(--color-ink);
  font-size: 0.875rem;
  cursor: pointer;
}

.sheet-handle__back:active {
  background: var(--color-surface-2);
}

.sheet-handle__icon {
  width: 1rem;
  height: 1rem;
}
</style>
