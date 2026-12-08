<script setup lang="ts">
import { onMounted, onUnmounted } from 'vue'

const emit = defineEmits<{
  (e: 'close'): void
}>()

const config = useRuntimeConfig()

const loginUrl = (provider: 'google' | 'github') => {
  const backendBaseUrl = String(config.public.backendBaseUrl).replace(/\/+$/, '')

  return `${backendBaseUrl}/api/auth/login/${provider}`
}

const loginWithGoogle = () => {
  window.location.href = loginUrl('google')
}

const loginWithGithub = () => {
  window.location.href = loginUrl('github')
}

/* ESC support */
const handleKey = (e: KeyboardEvent) => {
  if (e.key === 'Escape') emit('close')
}

onMounted(() => window.addEventListener('keydown', handleKey))
onUnmounted(() => window.removeEventListener('keydown', handleKey))
</script>

<template>
  <div
    class="overlay"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal">
      <!-- CLOSE -->
      <button
        class="close"
        aria-label="Close"
        @click="emit('close')"
      >
        ×
      </button>

      <!-- TITLE -->
      <div class="header">
        <h2>Log in</h2>
        <p>Log in to contribute</p>
      </div>

      <!-- ACTIONS -->
      <div class="actions">
        <button class="oauth-button google" @click="loginWithGoogle">
          Continue with Google
        </button>

        <button class="oauth-button github" @click="loginWithGithub">
          Continue with GitHub
        </button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.overlay {
  position: fixed;
  inset: 0;
  z-index: 1000;

  display: flex;
  justify-content: center;
  align-items: center;

  background: var(--color-surface);
}

.modal {
  width: min(420px, calc(100% - 2rem));
  padding: 1.75rem 2rem;
  border-radius: 18px;

  background:
    radial-gradient(
      1200px 400px at 50% -200px,
      color-mix(in srgb, var(--color-aurora) 6%, transparent),
      transparent
    ),
    var(--color-bg);

  border: 1px solid color-mix(in srgb, var(--color-accent-soft) 8%, transparent);

  box-shadow:
    0 20px 60px rgba(0, 0, 0, 0.6),
    inset 0 0 0 1px rgba(255, 255, 255, 0.02);

  display: flex;
  flex-direction: column;
  gap: 1.25rem;

  animation: scaleIn 0.18s ease;
}

/* HEADER */
.header h2 {
  font-size: 1.3rem;
  font-weight: 600;
  color: var(--color-ink);
}

.header p {
  font-size: 0.85rem;
  color: var(--color-accent-soft);
}

/* CLOSE */
.close {
  position: absolute;
  top: 1rem;
  right: 1rem;

  background: none;
  border: none;
  color: var(--color-accent-soft);
  font-size: 1.2rem;
  cursor: pointer;
}

/* ACTIONS */
.actions {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

/* BUTTONS */
.oauth-button {
  padding: 0.75rem;
  border-radius: 10px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.15s ease;
}

/* Google */
.oauth-button.google {
  background: var(--color-aurora);
  color: var(--color-on-aurora);
}

.oauth-button.google:hover {
  transform: translateY(-2px);
}

/* GitHub */
.oauth-button.github {
  background: rgba(255, 255, 255, 0.05);
  border: 1px solid color-mix(in srgb, var(--color-accent-soft) 20%, transparent);
  color: var(--color-ink);
}

.oauth-button.github:hover {
  background: rgba(255, 255, 255, 0.08);
}

@keyframes scaleIn {
  from {
    transform: scale(0.95);
    opacity: 0;
  }
  to {
    transform: scale(1);
    opacity: 1;
  }
}
</style>
