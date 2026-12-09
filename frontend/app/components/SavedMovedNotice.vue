<script setup lang="ts">
/**
 * The moment after sign-in when saves made in the browser have moved into the
 * account. `inline` is the Saved page's own copy; otherwise it floats under
 * the header on whatever page the visitor landed on.
 */
withDefaults(defineProps<{ inline?: boolean }>(), { inline: false })

const { moved } = useSaved()
const dismiss = () => {
  moved.value = null
}
</script>

<template>
  <div
    v-if="moved"
    role="status"
    class="moved"
    :class="inline ? 'moved--inline' : 'moved--floating'"
    data-test="saved-moved"
  >
    <UIcon
      name="i-lucide-check"
      class="moved__icon"
    />
    <div class="moved__body">
      <p class="moved__title">
        Your {{ moved.moved === 1 ? 'save' : `${moved.moved} saves` }} from this browser {{ moved.moved === 1 ? 'is' : 'are' }} now in your account
      </p>
      <p class="moved__text">
        <template v-if="moved.hadBefore > 0">
          You already had {{ moved.hadBefore }} saved, so you have {{ moved.total }}.
        </template>
        They now follow you to any device you sign in on.
      </p>
    </div>
    <div class="moved__actions">
      <NuxtLink
        v-if="!inline"
        to="/saved"
        class="moved__link"
        @click="dismiss"
      >
        See Saved
      </NuxtLink>
      <UButton
        color="neutral"
        variant="solid"
        @click="dismiss"
      >
        Got it
      </UButton>
    </div>
  </div>
</template>

<style scoped>
.moved {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 1rem;
  padding: 1rem 1.25rem;
  border: 1px solid var(--color-aurora);
  border-radius: var(--radius-md);
  background: var(--color-surface-2);
  color: var(--color-ink);
}

.moved--floating {
  position: fixed;
  top: 4.25rem;
  right: 1rem;
  z-index: 60;
  width: min(30rem, calc(100vw - 2rem));
  box-shadow: 0 12px 32px color-mix(in srgb, var(--color-shell) 70%, transparent);
}

.moved__icon {
  flex: none;
  width: 1.5rem;
  height: 1.5rem;
  color: var(--color-accent-soft);
}

.moved__body {
  flex: 1 1 16rem;
  min-width: 0;
}

.moved__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 1.25rem;
  line-height: 1.2;
  color: var(--color-white);
}

.moved__text {
  margin: 0.25rem 0 0;
  font-size: 0.9rem;
  color: var(--color-label);
}

.moved__actions {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  margin-left: auto;
}

.moved__link {
  min-height: 2.5rem;
  display: inline-flex;
  align-items: center;
  padding: 0 0.5rem;
  color: var(--color-accent-soft);
}
</style>
