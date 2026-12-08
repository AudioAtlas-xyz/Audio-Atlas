<script setup lang="ts">
import { ref, watch, computed, onMounted, onUnmounted, nextTick } from 'vue'
import GlassButton from '@/components/GlassButton.vue'
import { useAuth } from '@/composables/useAuth'
import { useApi } from '@/composables/useApi'
import { useUIState } from '@/composables/useUIState'

/**
 * API
 */
const { api } = useApi()

/**
 * Global auth state
 */
const { fetchUser } = useAuth()

const {
  pendingRegistrationId,
  suggestedUsername
} = useUIState()

/**
 * Emits
 */
const emit = defineEmits(['close', 'finished'])

/**
 * Local state
 */
const username = ref('')
const acceptedGuidelines = ref(false)
const acceptedPrivacy = ref(false)
const loading = ref(false)
const errorMessage = ref<string | null>(null)

const usernameStatus = ref<
  'idle' | 'checking' | 'available' | 'taken' | 'invalid'
>('idle')

/**
 * Input ref (auto focus)
 */
const inputRef = ref<HTMLInputElement | null>(null)

/**
 * Validation helpers
 */
const isValidUsername = (val: string) =>
  /^[a-zA-Z0-9_]{3,20}$/.test(val)

/**
 * Debounce + race control
 */
let debounceTimeout: ReturnType<typeof setTimeout> | null = null
let currentRequest = 0
let lastValue = ''

/**
 * Initialize username
 */
onMounted(async () => {
  if (suggestedUsername.value) {
    username.value = suggestedUsername.value
  }

  await nextTick()
  inputRef.value?.focus()

  window.addEventListener('keydown', handleKey)
})

onUnmounted(() => {
  window.removeEventListener('keydown', handleKey)
})

/**
 * ESC close
 */
const handleKey = (e: KeyboardEvent) => {
  if (e.key === 'Escape') emit('close')
}

/**
 * Username validation
 */
watch(username, (value) => {
  if (debounceTimeout) clearTimeout(debounceTimeout)

  if (value === lastValue) return
  lastValue = value

  if (!isValidUsername(value)) {
    usernameStatus.value = 'invalid'
    return
  }

  debounceTimeout = setTimeout(async () => {
    const requestId = ++currentRequest

    try {
      usernameStatus.value = 'checking'

      const res = await api<{ available: boolean }>(
        `/auth/check-username`,
        {
          params: { username: value }
        }
      )

      if (requestId !== currentRequest) return

      usernameStatus.value = res.available ? 'available' : 'taken'
    } catch {
      if (requestId !== currentRequest) return
      usernameStatus.value = 'invalid'
    }
  }, 400)
})

/**
 * UI helpers
 */
const statusText = computed(() => {
  switch (usernameStatus.value) {
    case 'checking': return 'Checking username...'
    case 'available': return 'Username available ✓'
    case 'taken': return 'Username is already taken'
    case 'invalid': return '3–20 characters, letters/numbers/underscore only'
    default: return ' '
  }
})

const statusClass = computed(() => ({
  success: usernameStatus.value === 'available',
  error:
    usernameStatus.value === 'taken' ||
    usernameStatus.value === 'invalid'
}))

const hasAcceptedAll = computed(() =>
  acceptedGuidelines.value && acceptedPrivacy.value
)

const canSubmit = computed(() =>
  !loading.value &&
  hasAcceptedAll.value &&
  usernameStatus.value === 'available'
)

/**
 * Complete onboarding
 */
const finish = async () => {
  const id = pendingRegistrationId.value
  if (!canSubmit.value || !id) return

  try {
    loading.value = true
    errorMessage.value = null

    const response = await api<{ token: string }>(
      `/auth/complete-onboarding`,
      {
        method: 'POST',
        body: {
          pendingRegistrationId: id,
          username: username.value,
          acceptedContributionGuidelines: acceptedGuidelines.value,
          acceptedPrivacyPolicy: acceptedPrivacy.value
        }
      }
    )

    localStorage.setItem('token', response.token)

    await fetchUser()

    pendingRegistrationId.value = null
    suggestedUsername.value = null

    // NOTE: the "Welcome, @user 👋" banner is fired by the SuccessModal
    // close handler in `layouts/default.vue`, NOT here. Firing it now would
    // hide it behind SuccessModal's full-screen backdrop.
    emit('finished')
  } catch (err: unknown) {
    console.error('Onboarding failed:', err)
    const fetchErr = err as { statusCode?: number; data?: unknown }
    const status = fetchErr?.statusCode
    const serverMessage = typeof fetchErr?.data === 'string' ? fetchErr.data : null
    if (status === 409) {
      errorMessage.value = 'Username is already taken. Please choose another.'
    } else if (status === 400) {
      errorMessage.value = serverMessage || 'Your session may have expired. Please log in again.'
    } else {
      errorMessage.value = serverMessage || 'Something went wrong. Please try again.'
    }
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div
    class="overlay"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal">
      <button class="close" @click="emit('close')">×</button>

      <h2>Choose a username</h2>

      <input
        ref="inputRef"
        v-model="username"
        type="text"
        placeholder="e.g. xxAfrobeats67Xx"
        class="username-input"
        @keyup.enter="canSubmit && finish()"
      >

      <div class="status-wrapper">
        <p class="status" :class="statusClass">
          <span
            v-if="usernameStatus === 'checking'"
            class="spinner"
          />
          {{ statusText }}
        </p>
      </div>

      <div class="checkbox-group">
        <label class="checkbox-row">
          <input v-model="acceptedGuidelines" type="checkbox">
          <span>
            I agree to the
            <a href="/contribution-guidelines" target="_blank" class="link-green">
              Contribution Guidelines
            </a>
          </span>
        </label>

        <label class="checkbox-row">
          <input v-model="acceptedPrivacy" type="checkbox">
          <span>
            I agree to the
            <a href="/privacy-policy" target="_blank" class="link-green">
              Privacy Policy
            </a>
          </span>
        </label>
      </div>

      <p class="hint" v-if="!hasAcceptedAll">
        Please accept both policies to continue
      </p>

      <p v-if="errorMessage" class="error-message">
        {{ errorMessage }}
      </p>

      <div class="buttons">
        <GlassButton @click="emit('close')">
          Cancel
        </GlassButton>

        <GlassButton
          variant="primary"
          :disabled="!canSubmit"
          @click="finish"
        >
          {{ loading ? 'Creating...' : 'Finish' }}
        </GlassButton>
      </div>
    </div>
  </div>
</template>

<style scoped>
.overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.45);
  display: flex;
  justify-content: center;
  align-items: center;
  z-index: 1000;
}

.modal {
  width: 480px;
  min-height: 280px;
  padding: 2rem;
  border-radius: 18px;
  background: var(--color-bg);
  border: 1px solid color-mix(in srgb, var(--color-starlight) 18%, transparent);
  color: var(--color-ink);
}

.close {
  position: absolute;
  top: 1rem;
  right: 1rem;
  background: none;
  border: none;
  color: var(--color-white);
  cursor: pointer;
}

.username-input {
  width: 100%;
  padding: 0.85rem;
  border-radius: 8px;
  border: 1px solid color-mix(in srgb, var(--color-starlight) 45%, transparent);
  background: transparent;
  color: var(--color-ink);
}

.status-wrapper {
  min-height: 22px;
  margin-top: 0.5rem;
}

.status {
  font-size: 0.75rem;
  display: flex;
  align-items: center;
  gap: 6px;
}

.status.success {
  color: var(--color-aurora);
}

.status.error {
  color: var(--color-danger);
}

.spinner {
  width: 12px;
  height: 12px;
  border: 2px solid rgba(255,255,255,0.2);
  border-top: 2px solid var(--color-aurora);
  border-radius: 50%;
  animation: spin 0.6s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.checkbox-group {
  margin-top: 1rem;
}

.checkbox-row {
  display: flex;
  gap: 0.6rem;
  margin-top: 0.5rem;
  font-size: 0.78rem;
}

.checkbox-row input {
  accent-color: var(--color-aurora);
  cursor: pointer;
}

.hint {
  font-size: 0.7rem;
  color: var(--color-label);
  margin-top: 0.5rem;
}

.error-message {
  font-size: 0.78rem;
  color: var(--color-danger);
  margin-top: 0.75rem;
}

.buttons {
  display: flex;
  justify-content: space-between;
  margin-top: 1.5rem;
}

.link-green {
  color: var(--color-aurora);
  text-decoration: none;
  font-weight: 500;
  cursor: pointer;
  transition: opacity 0.2s ease, text-decoration 0.2s ease;
}

.link-green:hover {
  opacity: 0.85;
  text-decoration: underline;
}
</style>