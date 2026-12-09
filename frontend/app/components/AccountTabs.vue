<script setup lang="ts">
/**
 * Sections of a signed-in person's own space: Saved, Contributions, and the
 * account settings (still the existing dialog).
 */
defineProps<{ savedCount?: number, contributionCount?: number | null }>()
const { openAccount } = useUIState()
</script>

<template>
  <nav
    aria-label="Your account"
    class="account-tabs"
  >
    <NuxtLink
      to="/saved"
      class="account-tabs__tab"
      active-class="account-tabs__tab--on"
    >
      Saved<span
        v-if="savedCount"
        class="account-tabs__count"
      >{{ savedCount }}</span>
    </NuxtLink>
    <NuxtLink
      to="/contributions"
      class="account-tabs__tab"
      active-class="account-tabs__tab--on"
    >
      Contributions<span
        v-if="contributionCount"
        class="account-tabs__count"
      >{{ contributionCount }}</span>
    </NuxtLink>
    <button
      type="button"
      class="account-tabs__tab"
      @click="openAccount"
    >
      Settings
    </button>
  </nav>
</template>

<style scoped>
.account-tabs {
  display: flex;
  gap: 0.25rem;
  overflow-x: auto;
  border-bottom: 1px solid var(--color-border);
}

.account-tabs__tab {
  display: inline-flex;
  align-items: center;
  min-height: 2.75rem;
  padding: 0 1rem;
  margin-bottom: -1px;
  border: 0;
  border-bottom: 2px solid transparent;
  background: none;
  color: var(--color-label);
  font-size: 0.95rem;
  text-decoration: none;
  white-space: nowrap;
  cursor: pointer;
}

.account-tabs__tab:hover {
  color: var(--color-ink);
}

.account-tabs__tab--on {
  color: var(--color-white);
  font-weight: 500;
  border-bottom-color: var(--color-aurora);
}

.account-tabs__count {
  margin-left: 0.4rem;
  color: var(--color-meta);
}
</style>
