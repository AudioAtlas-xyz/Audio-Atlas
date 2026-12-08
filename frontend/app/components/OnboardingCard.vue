<script setup lang="ts">
/**
 * First-visit hints, shown as a small card beside the globe rather than a
 * modal over it: the globe is the product, so a first-time visitor sees it
 * spinning and can click a country straight away. Fades in a moment after
 * load so the globe arrives first.
 */
const emit = defineEmits<{ (e: 'dismiss'): void }>()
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
        name="i-heroicons-x-mark"
        class="close__icon"
      />
    </button>

    <h2
      id="onboarding-title"
      class="title"
    >
      Welcome to Audio Atlas
    </h2>
    <p class="tagline">
      A living map of the world's music
    </p>

    <ul class="features">
      <li class="feature">
        <UIcon
          name="i-heroicons-globe-alt-20-solid"
          class="feature__icon"
        />
        <span>Spin the globe and click any country to hear its music</span>
      </li>
      <li class="feature">
        <UIcon
          name="i-heroicons-magnifying-glass-20-solid"
          class="feature__icon"
        />
        <span>Search across cultures, eras and continents</span>
      </li>
      <li class="feature">
        <UIcon
          name="i-heroicons-pencil-square-20-solid"
          class="feature__icon"
        />
        <span>Sign in to contribute genres and suggest edits</span>
      </li>
    </ul>

    <button
      type="button"
      class="cta"
      @click="emit('dismiss')"
    >
      Got it
    </button>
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
  font-size: 1.35rem;
  font-weight: 500;
  line-height: 1.2;
  color: var(--color-ink);
}

.tagline {
  margin: 0 0 0.9rem;
  font-size: 0.8rem;
  color: var(--color-label);
}

.features {
  list-style: none;
  margin: 0 0 1rem;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.6rem;
}

.feature {
  display: flex;
  align-items: flex-start;
  gap: 0.6rem;
  font-size: 0.82rem;
  line-height: 1.4;
  color: var(--color-space-50);
}

.feature__icon {
  width: 0.95rem;
  height: 0.95rem;
  flex-shrink: 0;
  margin-top: 0.12rem;
  color: var(--color-aurora);
}

.cta {
  padding: 0.45rem 1rem;
  border: none;
  border-radius: 8px;
  background: var(--color-aurora);
  color: var(--color-bg);
  font-size: 0.82rem;
  font-weight: 700;
  cursor: pointer;
  transition: opacity 0.2s ease;
}

.cta:hover {
  opacity: 0.88;
}

@media (max-width: 640px) {
  .card {
    left: 1rem;
    bottom: 6.5rem;
  }
}
</style>
