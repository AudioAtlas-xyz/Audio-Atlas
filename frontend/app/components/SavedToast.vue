<script setup lang="ts">
import { computed, onBeforeUnmount, watch } from 'vue'

/**
 * Confirms a save or removal for a few seconds, with Undo. Mounted once in
 * the layout. Not a dialog: it never takes focus and never blocks the page.
 */
const saved = useSaved()
const toast = saved.toast

let timer: ReturnType<typeof setTimeout> | undefined
const clear = () => {
  if (timer) clearTimeout(timer)
  timer = undefined
}
watch(() => toast.value?.at, (at) => {
  clear()
  if (at) {
    timer = setTimeout(() => {
      toast.value = null
    }, 6000)
  }
})
onBeforeUnmount(clear)

const message = computed(() => {
  const t = toast.value
  if (!t) return null
  const name = t.genre.name
  if (t.kind === 'removed') return { strong: `${name} removed from Saved.`, rest: '' }
  if (t.kind === 'failed') {
    return t.where === 'browser'
      ? { strong: `Couldn't save ${name}.`, rest: 'This browser is not letting us keep it, which happens in private browsing. Sign in to save it to an account instead.' }
      : { strong: `Couldn't update ${name}.`, rest: 'Check your connection and try again.' }
  }
  return t.where === 'browser'
    ? { strong: `${name} saved.`, rest: 'It stays in Saved on this browser, even after you close it.' }
    : { strong: `${name} saved.`, rest: 'Find it in Saved on any device you sign in on.' }
})

const undo = () => {
  const t = toast.value
  if (!t) return
  toast.value = null
  void saved.toggle(t.genre).then(() => {
    saved.toast.value = null
  })
}
</script>

<template>
  <div
    class="saved-toast-region"
    role="status"
    aria-live="polite"
  >
    <div
      v-if="toast && message && !saved.moved.value"
      class="saved-toast"
      data-test="saved-toast"
    >
      <UIcon
        :name="toast.kind === 'failed' ? 'i-lucide-triangle-alert' : toast.kind === 'removed' ? 'i-lucide-bookmark' : 'i-lucide-bookmark-check'"
        class="saved-toast__icon"
      />
      <p class="saved-toast__text">
        <strong>{{ message.strong }}</strong>
        <template v-if="message.rest">
          {{ ' ' }}<span>{{ message.rest }}</span>
        </template>
      </p>
      <div class="saved-toast__actions">
        <NuxtLink
          v-if="toast.kind === 'saved' && $route.path !== '/saved'"
          to="/saved"
          class="saved-toast__link"
          @click="toast = null"
        >
          Open Saved
        </NuxtLink>
        <button
          v-if="toast.kind !== 'failed'"
          type="button"
          class="saved-toast__btn"
          @click="undo"
        >
          Undo
        </button>
        <button
          type="button"
          class="saved-toast__btn"
          aria-label="Dismiss"
          @click="toast = null"
        >
          <UIcon
            name="i-lucide-x"
            class="size-4"
          />
        </button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.saved-toast-region {
  position: fixed;
  top: 4.25rem;
  right: 1rem;
  z-index: 60;
  width: min(30rem, calc(100vw - 2rem));
  pointer-events: none;
}

.saved-toast {
  pointer-events: auto;
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  gap: 0.25rem 0.75rem;
  padding: 0.75rem 0.5rem 0.5rem 1rem;
  border: 1px solid var(--color-border-light);
  border-radius: var(--radius-md);
  background: var(--color-surface-3);
  color: var(--color-ink);
  box-shadow: 0 12px 32px color-mix(in srgb, var(--color-shell) 70%, transparent);
}

.saved-toast__icon {
  flex: none;
  width: 1.2rem;
  height: 1.2rem;
  margin-top: 0.15rem;
  color: var(--color-aurora);
}

.saved-toast__text {
  flex: 1 1 14rem;
  margin: 0;
  font-size: 0.9rem;
  line-height: 1.4;
}

.saved-toast__text strong {
  font-weight: 600;
}

.saved-toast__text span {
  color: var(--color-label);
}

.saved-toast__actions {
  display: flex;
  align-items: center;
  flex: none;
  margin-left: auto;
}

.saved-toast__link,
.saved-toast__btn {
  min-height: 2.5rem;
  padding: 0 0.6rem;
  display: inline-flex;
  align-items: center;
  border: 0;
  background: none;
  font-size: 0.9rem;
  color: var(--color-label);
  cursor: pointer;
  text-decoration: none;
  white-space: nowrap;
}

.saved-toast__link {
  color: var(--color-accent-soft);
}

.saved-toast__link:hover,
.saved-toast__btn:hover {
  color: var(--color-ink);
}
</style>
