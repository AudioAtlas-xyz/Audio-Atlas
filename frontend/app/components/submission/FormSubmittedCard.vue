<script setup lang="ts">
defineProps<{ genreName: string }>()
defineEmits<{ (e: 'submit-another'): void }>()
</script>

<template>
  <div :class="$style.card">
    <div :class="$style.iconWrap">
      <span :class="$style.check">✓</span>
    </div>

    <p :class="$style.heading">
      Thanks! {{ genreName }} is now in review.
    </p>

    <p :class="$style.body">
      Your submission has been received and will be reviewed by our curatorial
      team. You'll be notified when it's approved or if the team has questions.
    </p>

    <div :class="$style.actions">
      <NuxtLink to="/" class="block">
        <UButton
          block
          class="justify-center"
          style="background: transparent; border: 1px solid color-mix(in srgb, var(--color-accent-soft) 25%, transparent); color: var(--color-accent-soft);"
        >
          Continue exploring
        </UButton>
      </NuxtLink>
      <UButton
        block
        class="justify-center"
        style="background-color: var(--color-aurora); color: var(--color-on-aurora); font-weight: 600;"
        @click="$emit('submit-another')"
      >
        Submit another genre
      </UButton>
    </div>
  </div>
</template>

<style module>
.card {
  width: min(420px, calc(100% - 3rem));
  margin: 8rem auto 4rem;
  padding: 2.5rem 2rem;
  border-radius: 6px;
  background-color: var(--color-surface);
  border: 1px solid var(--color-border);
  box-sizing: border-box;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 1.25rem;
  text-align: center;
  font-family: var(--font-sans);
}

.iconWrap {
  width: 52px;
  height: 52px;
  border-radius: 50%;
  background-color: color-mix(in srgb, var(--color-aurora) 8%, transparent);
  border: 1px solid var(--color-aurora);
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.check {
  font-size: 24px;
  color: var(--color-aurora);
  line-height: 1;
}

.heading {
  margin: 0;
  font-size: 18px;
  font-weight: 500;
  color: var(--color-ink);
  line-height: 1.4;
}

.body {
  margin: 0;
  font-size: 13px;
  font-weight: 300;
  line-height: 1.75;
  color: var(--color-meta);
}

.actions {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  width: 100%;
}


</style>
