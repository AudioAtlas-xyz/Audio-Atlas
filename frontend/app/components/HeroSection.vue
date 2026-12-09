<script setup lang="ts">
const props = defineProps<{
  breadCrumbItems: Array<{ label: string; to: string; active?: boolean }>
  badges: Array<{ label: string; to?: string }>
  name?: string
}>()
</script>

<template>
  <div class="space-y-6">

    <!-- BREADCRUMB -->
    <!-- Separator added to force arrow between breadcrumb items -->
    <UBreadcrumb
      v-if="props.breadCrumbItems?.length"
      :items="props.breadCrumbItems"
      :ui="{ separator: 'i-heroicons-chevron-right-20-solid' }"
    >
      <template #item-label="{ item, active }">
        <span :class="active ? 'text-aurora font-semibold' : 'text-muted'">
          {{ item.label }}
        </span>
      </template>
    </UBreadcrumb>

    <!-- TITLE + BADGES -->
    <div class="space-y-4">
      <div class="flex flex-wrap items-center gap-x-5 gap-y-3">
        <h1 class="font-display text-5xl tracking-[-0.04em] text-space-50 sm:text-[52px]">
          {{ props.name || '—' }}
        </h1>
        <!-- Actions beside the title, such as Save on a genre page. -->
        <slot name="actions" />
      </div>
      <div
        v-if="props.badges?.length"
        class="flex flex-wrap items-center gap-2"
      >
        <NuxtLink
          v-for="(badge, i) in props.badges"
          :key="`${badge.label}-${i}`"
          :to="badge.to"
          :class="badge.to ? 'transition-opacity hover:opacity-70' : 'pointer-events-none'"
        >
          <UBadge
            color="neutral"
            variant="outline"
            class="rounded-full border-meta px-2 py-1 text-[10px] font-medium uppercase tracking-[0.18em] text-space-50"
          >
            {{ badge.label }}
          </UBadge>
        </NuxtLink>
      </div>
    </div>

  </div>
</template>
