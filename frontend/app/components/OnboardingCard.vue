<script setup lang="ts">
/**
 * First-visit card, beside the globe rather than a modal over it: the globe is
 * the product, so a first-time visitor sees it spinning and can click a
 * country straight away. Its main button does something rather than explain:
 * "Take me somewhere" flies to a country and starts playing its music.
 * Fades in a moment after load so the globe arrives first.
 */
defineProps<{
  /** Countries with at least one genre; null until known. */
  countryCount: number | null
  busy: boolean
  error: string | null
}>()

const emit = defineEmits<{
  dismiss: []
  surprise: []
}>()
</script>

<template>
  <aside
    class="card"
    aria-labelledby="onboarding-title"
  >
    <button
      type="button"
      class="close"
      aria-label="Dismiss"
      @click="emit('dismiss')"
    >
      <UIcon
        name="i-lucide-x"
        class="close__icon"
      />
    </button>

    <h2
      id="onboarding-title"
      class="title"
    >
      Hear the world's music
    </h2>
    <p class="tagline">
      <template v-if="countryCount">
        Genres from {{ countryCount }} countries, mapped by people who love them.
      </template>
      <template v-else>
        A living map of the world's music, mapped by people who love it.
      </template>
      Not sure where to start?
    </p>

    <button
      type="button"
      class="cta"
      :disabled="busy"
      :aria-busy="busy"
      @click="emit('surprise')"
    >
      <UIcon
        :name="busy ? 'i-lucide-loader-circle' : 'i-lucide-play'"
        class="cta__icon"
        :class="{ 'cta__icon--spin': busy }"
      />
      {{ busy ? 'Finding somewhere…' : 'Take me somewhere' }}
    </button>

    <p
      v-if="error"
      class="error"
      role="alert"
    >
      {{ error }}
    </p>

    <p class="hint">
      Or spin the globe and click any country.
    </p>
  </aside>
</template>

<style scoped>
.card {
  position: fixed;
  z-index: 5;
  left: 1.5rem;
  bottom: 6rem;
  width: min(22rem, calc(100vw - 2rem));
  padding: 1.25rem 1.25rem 1.1rem;
  border: 1px solid color-mix(in srgb, var(--color-accent-soft) 22%, transparent);
  border-radius: 14px;
  background: var(--color-surface);
  box-shadow: 0 18px 48px rgba(0, 0, 0, 0.5);
  animation: card-in 0.5s ease 1.2s both;
}

@keyframes card-in {
  from { opacity: 0; transform: translateY(8px); }
  to { opacity: 1; transform: translateY(0); }
}

@media (prefers-reduced-motion: reduce) {
  .card { animation: none; }
}

.close {
  position: absolute;
  top: 0.6rem;
  right: 0.6rem;
  display: inline-flex;
  padding: 0.25rem;
  border: none;
  border-radius: 6px;
  background: transparent;
  color: var(--color-label);
  cursor: pointer;
}

.close:hover {
  color: var(--color-space-50);
}

.close__icon {
  width: 1rem;
  height: 1rem;
}

.title {
  margin: 0 1.5rem 0.2rem 0;
  font-family: var(--font-display);
  font-size: 1.6rem;
  font-weight: 500;
  line-height: 1.2;
  color: var(--color-ink);
}

.tagline {
  margin: 0 0 1rem;
  font-size: 0.9rem;
  line-height: 1.5;
  color: var(--color-label);
}

.cta {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 0.55rem;
  width: 100%;
  min-height: 2.9rem;
  border: none;
  border-radius: 10px;
  background: var(--color-aurora);
  color: var(--color-on-aurora);
  font-size: 0.95rem;
  font-weight: 600;
  cursor: pointer;
  transition: opacity 0.2s ease;
}

.cta:hover {
  opacity: 0.9;
}

.cta:disabled {
  cursor: progress;
  opacity: 0.8;
}

.cta:focus-visible,
.close:focus-visible {
  outline: 2px solid var(--color-accent-soft);
  outline-offset: 2px;
}

.cta__icon {
  width: 1.05rem;
  height: 1.05rem;
}

.cta__icon--spin {
  animation: spin 0.9s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

@media (prefers-reduced-motion: reduce) {
  .cta__icon--spin { animation: none; }
}

.error {
  margin: 0.6rem 0 0;
  font-size: 0.8rem;
  color: var(--color-danger);
}

.hint {
  margin: 0.7rem 0 0;
  font-size: 0.8rem;
  text-align: center;
  color: var(--color-meta);
}

@media (max-width: 640px) {
  .card {
    left: 1rem;
    bottom: 6.5rem;
  }
}
</style>
