<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useGroupings } from '~/composables/useGroupings'
import { CONTINENTS, groupingPath } from '~/utils/geography'

/**
 * "Browse" in the header: every continent and its regions, one click from any
 * page. `menu` is the desktop dropdown; `list` is the phone drawer's version,
 * one expandable row per continent.
 */
const props = withDefaults(defineProps<{ variant?: 'menu' | 'list' }>(), { variant: 'menu' })
const emit = defineEmits<{ (e: 'navigate'): void }>()

const { data: groupings } = useGroupings()

/**
 * The fixed continent order, filled in from the taxonomy. If the taxonomy
 * could not be loaded the continents are still listed, without regions or
 * counts, so the menu is never empty.
 */
const continents = computed(() => CONTINENTS.map((name) => {
  const g = groupings.value.find(x => x.continent === name)
  const regions = (g?.regions ?? []).filter(r => r.genreCount > 0 && r.region !== name)
  return { name, genreCount: g?.genreCount ?? null, regions }
}))

const open = ref(false)
const route = useRoute()
watch(() => route.fullPath, () => {
  open.value = false
})

const go = () => {
  open.value = false
  emit('navigate')
}
</script>

<template>
  <UPopover
    v-if="props.variant === 'menu'"
    v-model:open="open"
    :content="{ align: 'center', sideOffset: 14 }"
    :ui="{ content: 'z-[60] rounded-lg border border-border bg-surface shadow-2xl shadow-black/50' }"
  >
    <button
      type="button"
      class="browse-trigger"
      :aria-expanded="open"
    >
      Browse
      <UIcon
        name="i-lucide-chevron-down"
        class="browse-trigger__icon"
        :class="{ 'browse-trigger__icon--open': open }"
      />
    </button>

    <template #content>
      <nav
        class="browse-menu"
        aria-label="Browse by continent and region"
      >
        <div
          v-for="c in continents"
          :key="c.name"
          class="browse-menu__group"
        >
          <NuxtLink
            :to="groupingPath(c.name)"
            class="browse-menu__continent"
            @click="go"
          >
            {{ c.name }}
            <span
              v-if="c.genreCount !== null"
              class="browse-menu__count"
            >{{ c.genreCount }}</span>
          </NuxtLink>
          <ul
            v-if="c.regions.length"
            class="browse-menu__regions"
          >
            <li
              v-for="r in c.regions"
              :key="r.region"
            >
              <NuxtLink
                :to="groupingPath(r.region)"
                class="browse-menu__region"
                @click="go"
              >
                {{ r.region }}
                <span class="browse-menu__count">{{ r.genreCount }}</span>
              </NuxtLink>
            </li>
          </ul>
        </div>
      </nav>
    </template>
  </UPopover>

  <nav
    v-else
    class="browse-list"
    aria-label="Browse by continent and region"
  >
    <p class="browse-list__label">
      Browse
    </p>
    <details
      v-for="c in continents"
      :key="c.name"
      class="browse-list__item"
    >
      <summary class="browse-list__summary">
        <span>{{ c.name }}</span>
        <UIcon
          name="i-lucide-chevron-down"
          class="browse-list__chevron"
        />
      </summary>
      <ul class="browse-list__regions">
        <li>
          <NuxtLink
            :to="groupingPath(c.name)"
            class="browse-list__link browse-list__link--all"
            @click="go"
          >
            All of {{ c.name }}
            <span
              v-if="c.genreCount !== null"
              class="browse-menu__count"
            >{{ c.genreCount }}</span>
          </NuxtLink>
        </li>
        <li
          v-for="r in c.regions"
          :key="r.region"
        >
          <NuxtLink
            :to="groupingPath(r.region)"
            class="browse-list__link"
            @click="go"
          >
            {{ r.region }}
            <span class="browse-menu__count">{{ r.genreCount }}</span>
          </NuxtLink>
        </li>
      </ul>
    </details>
  </nav>
</template>

<style scoped>
/* ── Desktop dropdown ─────────────────────────────────────── */

.browse-trigger {
  display: inline-flex;
  gap: 0.25rem;
  align-items: center;
  padding: 0;
  border: none;
  background: none;
  color: var(--color-ink);
  font-size: 0.9rem;
  cursor: pointer;
  transition: opacity 0.2s ease;
}

.browse-trigger:hover {
  opacity: 0.7;
}

.browse-trigger__icon {
  width: 0.9rem;
  height: 0.9rem;
  transition: transform 0.15s ease;
}

.browse-trigger__icon--open {
  transform: rotate(180deg);
}

.browse-menu {
  display: grid;
  grid-template-columns: repeat(3, minmax(12rem, 1fr));
  gap: 1.25rem 1.75rem;
  width: min(44rem, calc(100vw - 2rem));
  padding: 1.25rem 1.5rem;
}

.browse-menu__group {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}

.browse-menu__continent {
  display: inline-flex;
  gap: 0.4rem;
  align-items: baseline;
  font-family: var(--font-display);
  font-size: 1.05rem;
  color: var(--color-ink);
  text-decoration: none;
}

.browse-menu__continent:hover,
.browse-menu__region:hover {
  color: var(--color-aurora);
}

.browse-menu__regions {
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
}

.browse-menu__region {
  display: inline-flex;
  gap: 0.4rem;
  align-items: baseline;
  font-size: 0.82rem;
  color: var(--color-label);
  text-decoration: none;
}

.browse-menu__count {
  font-family: var(--font-mono);
  font-size: 0.7rem;
  color: var(--color-meta);
}

/* ── Phone drawer ─────────────────────────────────────────── */

.browse-list {
  display: flex;
  flex-direction: column;
}

.browse-list__label {
  padding: 0 1rem 0.35rem;
  font-size: 0.75rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--color-meta);
}

.browse-list__summary {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0.7rem 1rem;
  border-radius: 12px;
  font-size: 1rem;
  color: var(--color-accent-soft);
  cursor: pointer;
  list-style: none;
}

.browse-list__summary::-webkit-details-marker {
  display: none;
}

.browse-list__summary:hover {
  background: color-mix(in srgb, var(--color-accent-soft) 8%, transparent);
  color: var(--color-ink);
}

.browse-list__chevron {
  width: 1rem;
  height: 1rem;
  transition: transform 0.15s ease;
}

.browse-list__item[open] .browse-list__chevron {
  transform: rotate(180deg);
}

.browse-list__regions {
  display: flex;
  flex-direction: column;
  padding: 0 0 0.5rem 1rem;
}

.browse-list__link {
  display: flex;
  gap: 0.5rem;
  align-items: baseline;
  padding: 0.5rem 1rem;
  border-radius: 10px;
  font-size: 0.92rem;
  color: var(--color-label);
  text-decoration: none;
}

.browse-list__link--all {
  color: var(--color-ink);
}

.browse-list__link:hover {
  background: color-mix(in srgb, var(--color-accent-soft) 8%, transparent);
  color: var(--color-ink);
}
</style>
