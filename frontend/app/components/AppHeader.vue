<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { useRoute } from 'vue-router'
import GlassPanel from '@/components/GlassPanel.vue'
import GlassButton from '@/components/GlassButton.vue'
import AccountDetails from '@/components/UserFlow/AccountDetails.vue'
import { useAuth } from '@/composables/useAuth'
import { useUIState } from '@/composables/useUIState'

const { user, logout, isAdmin } = useAuth()
const { count: savedCount } = useSaved()
const savedLabel = computed(() =>
  savedCount.value ? `Saved, ${savedCount.value} genre${savedCount.value === 1 ? '' : 's'}` : 'Saved'
)
const {
  showAccount,
  openAccount,
  closeAccount,
  triggerAppBanner
} = useUIState()

const handleUsernameUpdated = (u: string) => {
  triggerAppBanner(`Username updated to ${u} ✨`)
}

const emit = defineEmits<{
  (e: 'login'): void
  (e: 'account-deleted'): void
}>()

const menuOpen = ref(false)
const route = useRoute()

// Close drawer on navigation
watch(() => route.path, () => { menuOpen.value = false })

// Lock body scroll while drawer is open
watch(menuOpen, (open) => {
  if (typeof document !== 'undefined') {
    document.body.style.overflow = open ? 'hidden' : ''
  }
})

onBeforeUnmount(() => {
  if (typeof document !== 'undefined') {
    document.body.style.overflow = ''
  }
})
</script>

<template>
  <header class="app-header">
    <GlassPanel
      class="nav-panel"
      :hover="false"
    >
      <!-- Brand — always visible -->
      <div class="left">
        <NuxtLink to="/" class="brand" @click="menuOpen = false">
          Audio Atlas
        </NuxtLink>
      </div>

      <!-- Desktop nav -->
      <nav class="nav-links">
        <NuxtLink to="/">Explore</NuxtLink>
        <BrowseMenu />
        <NuxtLink v-if="isAdmin" to="/admin" class="nav-admin">Admin</NuxtLink>
        <NuxtLink v-if="user" to="/submission-form" class="nav-contribute">Contribute</NuxtLink>
        <button v-else class="nav-contribute" @click="emit('login')">Contribute</button>
      </nav>

      <!-- Desktop right -->
      <div class="right">
        <SearchBar />
        <NuxtLink
          to="/saved"
          class="saved-link"
          :aria-label="savedLabel"
        >
          <UIcon
            :name="savedCount ? 'i-lucide-bookmark-check' : 'i-lucide-bookmark'"
            class="saved-link__icon"
          />
          <span>Saved</span>
          <span
            v-if="savedCount"
            class="saved-link__count"
          >{{ savedCount }}</span>
        </NuxtLink>
        <template v-if="user">
          <NuxtLink
            to="/contributions"
            class="contrib-link"
          >
            Contributions
          </NuxtLink>
          <span class="user-name" @click="openAccount">
            {{ user.username || user.email }}
          </span>
          <GlassButton @click="() => logout()">Logout</GlassButton>
        </template>
        <GlassButton v-else @click="emit('login')">
          Sign in
        </GlassButton>
      </div>

      <!-- Mobile: Saved, then hamburger / close -->
      <NuxtLink
        to="/saved"
        class="mobile-saved"
        :aria-label="savedLabel"
        @click="menuOpen = false"
      >
        <UIcon
          :name="savedCount ? 'i-lucide-bookmark-check' : 'i-lucide-bookmark'"
          class="mobile-menu-btn__icon"
        />
        <span
          v-if="savedCount"
          class="saved-link__count"
        >{{ savedCount }}</span>
      </NuxtLink>
      <button
        class="mobile-menu-btn"
        :aria-label="menuOpen ? 'Close menu' : 'Open menu'"
        :aria-expanded="menuOpen"
        aria-controls="mobile-menu"
        @click="menuOpen = !menuOpen"
      >
        <UIcon
          :name="menuOpen ? 'i-lucide-x' : 'i-lucide-menu'"
          class="mobile-menu-btn__icon"
        />
      </button>
    </GlassPanel>

    <!-- Mobile drawer -->
    <Transition name="drawer">
      <div v-if="menuOpen" id="mobile-menu" class="mobile-drawer">

        <!-- The header's menu button turns into the close button while the
             drawer is open, so the drawer needs no second one. -->
        <!-- Search -->
        <div class="drawer-search">
          <SearchBar />
        </div>

        <!-- Nav links -->
        <nav class="drawer-nav">
          <NuxtLink to="/" class="drawer-link" @click="menuOpen = false">
            <UIcon name="i-lucide-globe" class="drawer-link__icon" />
            Explore
          </NuxtLink>
          <NuxtLink to="/saved" class="drawer-link" @click="menuOpen = false">
            <UIcon name="i-lucide-bookmark" class="drawer-link__icon" />
            Saved<template v-if="savedCount"> · {{ savedCount }}</template>
          </NuxtLink>
          <NuxtLink
            v-if="isAdmin"
            to="/admin"
            class="drawer-link drawer-link--admin"
            @click="menuOpen = false"
          >
            <UIcon name="i-lucide-settings" class="drawer-link__icon" />
            Admin
          </NuxtLink>
        </nav>

        <BrowseMenu
          variant="list"
          @navigate="menuOpen = false"
        />

        <div class="drawer-divider" />

        <!-- Account section -->
        <div class="drawer-account">
          <template v-if="user">
            <NuxtLink
              to="/submission-form"
              class="drawer-contribute"
              @click="menuOpen = false"
            >
              Contribute a genre
            </NuxtLink>
            <NuxtLink
              to="/contributions"
              class="drawer-link"
              @click="menuOpen = false"
            >
              <UIcon name="i-lucide-list-checks" class="drawer-link__icon" />
              Your contributions
            </NuxtLink>
            <button
              class="drawer-link drawer-link--account"
              @click="openAccount(); menuOpen = false"
            >
              <UIcon name="i-lucide-user" class="drawer-link__icon" />
              {{ user.username || user.email }}
            </button>
            <button
              class="drawer-link drawer-link--logout"
              @click="() => { logout(); menuOpen = false }"
            >
              <UIcon name="i-lucide-log-out" class="drawer-link__icon" />
              Logout
            </button>
          </template>

          <template v-else>
            <button
              class="drawer-contribute"
              @click="emit('login'); menuOpen = false"
            >
              Contribute a genre
            </button>
            <GlassButton
              variant="primary"
              class="drawer-signin"
              @click="emit('login'); menuOpen = false"
            >
              Sign in
            </GlassButton>
          </template>
        </div>

      </div>
    </Transition>
  </header>

  <AccountDetails
    :open="showAccount"
    @close="closeAccount"
    @username-updated="handleUsernameUpdated"
    @account-deleted="emit('account-deleted')"
  />
</template>

<style scoped>
/* ── Shared ────────────────────────────────────────────────── */

.app-header {
  position: fixed;
  top: 0;
  left: 0;
  width: 100%;
  z-index: 50;
  display: flex;
  justify-content: center;
}

/* Edge to edge at every width, like the footer: no side borders or rounded
   corners, only the rule along the bottom. Scoped under .app-header to beat
   GlassPanel's own border and radius. */
.app-header .nav-panel {
  display: grid;
  align-items: center;
  width: 100%;
  height: 3.5rem;
  border: 0;
  border-bottom: 1px solid var(--color-border);
  border-radius: 0;
}

.brand {
  padding: 0.4rem 0.8rem;
  border-radius: 10px;
  font-family: var(--font-display);
  font-size: 1.2rem;
  font-weight: 500;
  color: var(--color-ink);
  text-decoration: none;
  transition: background 0.2s ease, opacity 0.2s ease;
  white-space: nowrap;
}

.brand:hover {
  background: rgba(255, 255, 255, 0.05);
  opacity: 0.9;
}

/* ── Desktop layout ────────────────────────────────────────── */

@media (min-width: 768px) {
  .nav-panel {
    grid-template-columns: 1fr auto 1fr;
    /* The brand link has 0.8rem of its own padding, so its text lines up
       with the continent chips and "How it works" at 1.5rem. */
    padding: 0 1.5rem 0 0.7rem;
  }

  .left {
    display: flex;
    justify-content: flex-start;
  }

  .nav-links {
    display: flex;
    align-items: center;
    gap: 2rem;
  }

  .nav-links :deep(a) {
    font-size: 0.9rem;
    color: var(--color-ink);
    text-decoration: none;
    transition: opacity 0.2s ease;
  }

  .nav-links :deep(a:hover) {
    opacity: 0.7;
  }

  .nav-links :deep(a.nav-admin) {
    color: var(--color-accent-soft);
  }

  .nav-contribute {
    font-size: 0.9rem;
    color: var(--color-on-aurora);
    font-weight: 500;
    text-decoration: none;
    background: var(--color-aurora);
    border: 1px solid var(--color-aurora);
    border-radius: var(--radius-md);
    padding: 0.35rem 0.85rem;
    cursor: pointer;
    transition: background 0.2s ease;
  }

  /* Beats the plain nav-link colour above, which also matches this <a>. */
  .nav-links :deep(a.nav-contribute) {
    color: var(--color-on-aurora);
  }

  .nav-contribute:hover {
    background: var(--color-aurora-400);
  }

  .right {
    display: flex;
    justify-content: flex-end;
    align-items: center;
    gap: 0.75rem;
  }

  .contrib-link {
    font-size: 0.9rem;
    color: var(--color-label);
    text-decoration: none;
    white-space: nowrap;
  }

  .contrib-link:hover,
  .contrib-link.router-link-active {
    color: var(--color-ink);
  }

  .user-name {
    cursor: pointer;
    color: var(--color-accent-soft);
    font-size: 0.9rem;
    white-space: nowrap;
  }

  .mobile-menu-btn,
  .mobile-saved {
    display: none;
  }

  .saved-link {
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    min-height: 2.25rem;
    padding: 0 0.6rem;
    border: 1px solid var(--color-border-light);
    border-radius: var(--radius-md);
    font-size: 0.9rem;
    color: var(--color-ink);
    text-decoration: none;
    white-space: nowrap;
    transition: border-color 0.2s ease;
  }

  .saved-link:hover,
  .saved-link.router-link-active {
    border-color: var(--color-aurora);
  }

  .saved-link__icon {
    width: 1.05rem;
    height: 1.05rem;
    color: var(--color-aurora);
  }
}

.saved-link__count {
  min-width: 1.25rem;
  height: 1.25rem;
  padding: 0 0.35rem;
  border-radius: 999px;
  background: var(--color-aurora);
  color: var(--color-on-aurora);
  font-size: 0.75rem;
  font-weight: 600;
  line-height: 1.25rem;
  text-align: center;
}

/* ── Mobile layout ─────────────────────────────────────────── */

@media (max-width: 767px) {
  .nav-panel {
    grid-template-columns: 1fr auto auto;
    gap: 0.25rem;
    padding: 0 1.25rem;
  }

  .mobile-saved {
    display: flex;
    align-items: center;
    gap: 0.25rem;
    min-width: 2.75rem;
    height: 2.75rem;
    justify-content: center;
    border-radius: 8px;
    color: var(--color-aurora);
    text-decoration: none;
  }

  .left {
    display: flex;
    align-items: center;
  }

  .nav-links,
  .right {
    display: none;
  }

  .mobile-menu-btn {
    display: flex;
    align-items: center;
    justify-content: center;
    width: 2.25rem;
    height: 2.25rem;
    background: none;
    border: none;
    border-radius: 8px;
    color: var(--color-accent-soft);
    cursor: pointer;
    transition: background 0.15s ease;
    flex-shrink: 0;
  }

  .mobile-menu-btn:hover {
    background: rgba(255, 255, 255, 0.06);
  }

  .mobile-menu-btn__icon {
    width: 1.3rem;
    height: 1.3rem;
  }
}

/* ── Mobile drawer ─────────────────────────────────────────── */

.mobile-drawer {
  position: fixed;
  top: 3.5rem;
  left: 0;
  right: 0;
  bottom: 0;
  z-index: 49;
  background: var(--color-bg);
  border-top: 1px solid color-mix(in srgb, var(--color-accent-soft) 12%, transparent);
  padding: 1.25rem 1.25rem 2rem;
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
  overflow-y: auto;
}

/* Never show the drawer on desktop */
@media (min-width: 768px) {
  .mobile-drawer {
    display: none;
  }
}

.drawer-search :deep(.search-wrapper) {
  width: 100%;
}

.drawer-nav {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
}

.drawer-link {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.85rem 1rem;
  border-radius: 12px;
  font-size: 1rem;
  color: var(--color-accent-soft);
  text-decoration: none;
  background: none;
  border: none;
  width: 100%;
  text-align: left;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease;
}

.drawer-link:hover,
.drawer-link:active {
  background: color-mix(in srgb, var(--color-accent-soft) 8%, transparent);
  color: var(--color-ink);
}

.drawer-link--admin {
  color: var(--color-aurora);
}

.drawer-link--account {
  color: var(--color-accent-soft);
  font-weight: 500;
}

.drawer-link--logout {
  color: var(--color-meta);
}

.drawer-link__icon {
  width: 1.1rem;
  height: 1.1rem;
  flex-shrink: 0;
}

.drawer-divider {
  height: 1px;
  background: color-mix(in srgb, var(--color-accent-soft) 8%, transparent);
}

.drawer-account {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  margin-top: auto;
}

.drawer-contribute {
  display: block;
  width: 100%;
  padding: 0.85rem 1rem;
  border-radius: 12px;
  text-align: center;
  font-size: 1rem;
  font-weight: 600;
  color: var(--color-aurora);
  background: color-mix(in srgb, var(--color-aurora) 8%, transparent);
  border: 1px solid color-mix(in srgb, var(--color-aurora) 20%, transparent);
  text-decoration: none;
  cursor: pointer;
  transition: background 0.15s ease;
}

.drawer-contribute:hover,
.drawer-contribute:active {
  background: color-mix(in srgb, var(--color-aurora) 14%, transparent);
}

.drawer-signin {
  width: 100%;
}

/* ── Drawer transition ─────────────────────────────────────── */

.drawer-enter-active,
.drawer-leave-active {
  transition: opacity 0.2s ease, transform 0.2s ease;
}

.drawer-enter-from,
.drawer-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}
</style>
