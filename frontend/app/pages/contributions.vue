<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { MyContribution } from '~/types/saved'
import { genrePath } from '~/utils/genreSlug'
import { contributionGroup, contributionStatus, shortDate, type ContributionFilter } from '~/utils/contributions'

/**
 * Your own submissions and what became of them: waiting, in cultural review,
 * live (with a link), or not accepted (with the curator's reason). Only the
 * signed-in person sees this; it is not indexed.
 */
useHead({ title: 'Your contributions · Audio Atlas', meta: [{ name: 'robots', content: 'noindex' }] })

const { user } = useAuth()
const { openLogin } = useUIState()
const { api } = useApi()
const saved = useSaved()

const items = ref<MyContribution[] | null>(null)
const failed = ref(false)
const filter = ref<ContributionFilter>('all')

watch(() => user.value?.userId ?? null, async (id) => {
  items.value = null
  failed.value = false
  if (!id) return
  try {
    items.value = await api<MyContribution[]>('/user/contributions')
  } catch (err) {
    console.error('[contributions] could not load:', err)
    failed.value = true
  }
}, { immediate: true })

const counts = computed(() => {
  const c = { all: 0, live: 0, review: 0, rejected: 0 }
  for (const i of items.value ?? []) {
    c.all++
    c[contributionGroup(i)]++
  }
  return c
})
const filters = computed(() => ([
  { key: 'all', label: 'All' },
  { key: 'live', label: 'Live' },
  { key: 'review', label: 'In review' },
  { key: 'rejected', label: 'Not accepted' }
] as const).filter(f => f.key === 'all' || counts.value[f.key] > 0))
const liveLine = computed(() => {
  const live = `contribution${counts.value.live === 1 ? '' : 's'} live`
  return counts.value.review ? `${live}, ${counts.value.review} in review` : live
})
const shown = computed(() => (items.value ?? []).filter(i => filter.value === 'all' || contributionGroup(i) === filter.value))
</script>

<template>
  <div class="mx-auto max-w-[1200px] px-6 pb-16 sm:px-10">
    <h1 class="font-display text-5xl tracking-[-0.03em] text-space-50 sm:text-[52px]">
      Your contributions
    </h1>

    <div
      v-if="!user"
      class="mt-6 max-w-[60ch] rounded-md border border-border bg-surface p-6"
    >
      <p class="text-label">
        Sign in to see the genres and edits you have sent, and what curators decided.
      </p>
      <UButton
        class="mt-4"
        color="neutral"
        variant="solid"
        @click="openLogin"
      >
        Sign in
      </UButton>
    </div>

    <template v-else>
      <AccountTabs
        class="mt-6"
        :saved-count="saved.count.value"
        :contribution-count="items?.length ?? null"
      />

      <div class="mt-6 grid items-start gap-8 lg:grid-cols-[minmax(0,1fr)_300px]">
        <section>
          <p
            v-if="failed"
            class="text-label"
          >
            Your contributions could not be loaded just now. They are safe; try again in a moment.
          </p>
          <p
            v-else-if="!items"
            class="text-meta"
          >
            Loading your contributions…
          </p>
          <div
            v-else-if="!items.length"
            class="rounded-md border border-border bg-surface p-6"
            data-test="contributions-empty"
          >
            <p class="font-display text-2xl text-space-50">
              Nothing sent yet
            </p>
            <p class="mt-2 max-w-[60ch] text-label">
              Know a genre the atlas is missing, or something a genre page gets wrong? Send it in and follow it here, from review to live.
            </p>
          </div>

          <template v-else>
            <div
              class="mb-4 flex flex-wrap gap-2"
              role="group"
              aria-label="Show"
            >
              <button
                v-for="f in filters"
                :key="f.key"
                type="button"
                class="chip"
                :class="{ 'chip--on': filter === f.key }"
                :aria-pressed="filter === f.key"
                @click="filter = f.key"
              >
                {{ f.label }} {{ counts[f.key] }}
              </button>
            </div>

            <article
              v-for="c in shown"
              :key="c.id"
              class="card"
              data-test="contribution"
            >
              <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
                <span
                  class="status"
                  :class="`status--${c.status}`"
                >
                  <UIcon
                    :name="c.status === 'approved' ? 'i-lucide-circle-check' : c.status === 'rejected' ? 'i-lucide-circle-x' : c.status === 'on-hold' ? 'i-lucide-shield' : 'i-lucide-clock'"
                    class="size-3.5"
                  />
                  {{ contributionStatus(c).label }}
                </span>
                <span class="text-sm text-meta">{{ c.kind === 'edit' ? 'Edit to a genre' : 'New genre' }}</span>
                <span class="ml-auto text-sm text-meta">
                  Sent {{ shortDate(c.submittedAt) }}<template v-if="c.reviewedAt"> · reviewed {{ shortDate(c.reviewedAt) }}</template>
                </span>
              </div>
              <h2 class="mt-2 font-display text-2xl text-space-50">
                {{ c.name }}
              </h2>
              <p
                v-if="c.countries.length"
                class="text-sm text-meta"
              >
                {{ c.countries.join(', ') }}
              </p>
              <p
                v-if="contributionStatus(c).text"
                class="mt-1 max-w-[68ch] text-label"
              >
                {{ contributionStatus(c).text }}
              </p>
              <template v-if="c.status === 'rejected'">
                <p class="mt-1 text-label">
                  Reason: {{ c.rejectionReason || 'Not given.' }}
                </p>
                <blockquote
                  v-if="c.curatorNote"
                  class="mt-2 rounded bg-surface-2 px-4 py-3 text-space-50"
                >
                  {{ c.curatorNote }}
                  <span class="mt-1 block text-sm text-meta">Note from the curator</span>
                </blockquote>
              </template>
              <div class="mt-2 flex flex-wrap gap-x-5">
                <NuxtLink
                  v-if="c.liveGenreName"
                  :to="genrePath({ name: c.liveGenreName })"
                  class="link"
                >
                  See {{ c.liveGenreName }}
                </NuxtLink>
                <template v-if="c.status === 'rejected'">
                  <NuxtLink
                    to="/contribution-guidelines"
                    class="link"
                  >
                    Read the contribution guidelines
                  </NuxtLink>
                  <NuxtLink
                    to="/submission-form"
                    class="link"
                  >
                    Send a new version
                  </NuxtLink>
                </template>
              </div>
            </article>
          </template>
        </section>

        <aside
          v-if="items"
          class="rounded-md border border-border bg-surface p-5"
        >
          <h2 class="font-display text-xl text-space-50">
            Your mark on the atlas
          </h2>
          <p class="mt-3 font-display text-5xl leading-none text-space-50">
            {{ counts.live }}
          </p>
          <p class="mt-1 text-sm text-label">
            {{ liveLine }}
          </p>
          <hr class="my-4 border-border">
          <p class="text-sm text-label">
            Only you see what is waiting or not accepted.
          </p>
          <NuxtLink
            to="/submission-form"
            class="mt-4 flex min-h-11 items-center justify-center rounded-md bg-aurora font-semibold text-on-aurora"
          >
            Submit a genre
          </NuxtLink>
        </aside>
      </div>
    </template>
  </div>
</template>

<style scoped>
.chip {
  min-height: 2.25rem;
  padding: 0 0.9rem;
  border: 1px solid var(--color-border);
  border-radius: 999px;
  background: none;
  color: var(--color-label);
  font-size: 0.9rem;
  cursor: pointer;
}

.chip--on {
  border-color: var(--color-aurora);
  background: var(--color-surface-2);
  color: var(--color-white);
}

.card {
  margin-bottom: 0.75rem;
  padding: 1rem 1.25rem;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface);
}

.status {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.1rem 0.6rem;
  border: 1px solid;
  border-radius: 999px;
  font-size: 0.8rem;
  font-weight: 500;
}

.status--approved {
  color: var(--color-sacred);
  background: var(--color-sacred-bg);
  border-color: var(--color-sacred-border);
}

.status--pending {
  color: var(--color-notice);
  background: var(--color-notice-bg);
  border-color: var(--color-notice-border);
}

.status--on-hold {
  color: var(--color-disputed);
  background: var(--color-disputed-bg);
  border-color: var(--color-disputed-border);
}

.status--rejected {
  color: var(--color-danger);
  background: var(--color-surface-2);
  border-color: var(--color-danger-strong);
}

.link {
  display: inline-flex;
  align-items: center;
  min-height: 2.5rem;
  color: var(--color-accent-soft);
}

.link:hover {
  color: var(--color-ink);
}
</style>
