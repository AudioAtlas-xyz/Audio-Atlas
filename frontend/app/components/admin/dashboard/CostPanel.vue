<script setup lang="ts">
import { computed } from 'vue'
import type { CostPanel } from '~/types/dashboard'
import { costBars, formatCost } from '~/utils/cost'

const props = defineProps<{
  data: CostPanel
}>()

const spend = computed(() => formatCost(props.data.azureMonthlySpend, props.data.currency))

const bars = computed(() =>
  props.data.status === 'ok' ? costBars(props.data.months) : []
)

const source = computed(() => {
  if (props.data.status === 'manual') return 'Entered by hand, not read from Azure'
  if (props.data.status !== 'ok' || !props.data.retrievedAt) return null
  const checked = new Intl.DateTimeFormat('en-GB', {
    day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit'
  }).format(new Date(props.data.retrievedAt))
  return `From Azure, checked ${checked}. Azure can run a few days behind.`
})
</script>

<template>
  <div class="space-y-6">
    <div class="border-b border-border pb-4">
      <h2 class="font-display text-[22px] tracking-[-0.02em] text-space-50">
        Cost
      </h2>
      <p class="mt-1 text-xs text-meta">
        Whole Azure subscription. The filters above do not apply here.
      </p>
    </div>

    <div class="grid gap-5 lg:grid-cols-3">
      <div class="min-w-0 rounded-md border border-border bg-surface p-5">
        <p class="font-mono text-[10px] uppercase tracking-[0.18em] text-meta">
          Azure spend this month
        </p>
        <p class="mt-2 font-display text-3xl tracking-[-0.02em] text-space-50">
          {{ spend }}
        </p>
        <p
          v-if="source"
          class="mt-1 text-[11px] text-meta"
        >
          {{ source }}
        </p>
        <p
          v-if="data.message"
          class="mt-3 text-xs text-label"
        >
          {{ data.message }}
        </p>
      </div>

      <div
        v-if="bars.length"
        class="min-w-0 rounded-md border border-border bg-surface p-5 lg:col-span-2"
      >
        <p
          id="azure-cost-chart"
          class="mb-4 font-mono text-[10px] uppercase tracking-[0.18em] text-meta"
        >
          Azure spend by month<template v-if="data.currency">
            ({{ data.currency }})
          </template>
        </p>
        <ol
          class="flex"
          aria-labelledby="azure-cost-chart"
        >
          <li
            v-for="bar in bars"
            :key="bar.month"
            class="min-w-0 flex-1 text-center"
          >
            <div class="flex h-36 flex-col items-center justify-end border-b border-border-light">
              <span class="mb-1.5 text-[11px] text-space-300 sm:text-xs">{{ bar.value }}</span>
              <div
                class="w-full max-w-10 shrink-0 rounded-t-sm bg-aurora"
                :style="{ height: `${bar.heightPercent * 0.8}%` }"
                aria-hidden="true"
              />
            </div>
            <p class="mt-2 text-[11px] text-meta">
              {{ bar.label }}<span
                v-if="bar.current"
                class="block"
              >so far</span>
            </p>
          </li>
        </ol>
      </div>
    </div>
  </div>
</template>
