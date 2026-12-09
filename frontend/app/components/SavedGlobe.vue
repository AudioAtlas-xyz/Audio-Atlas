<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { countryCentre, geometryRings, ringsPath, viewCentre, type CountryShape } from '~/utils/orthographic'

/**
 * A still globe with the countries of your saves lit, turned to face them.
 * Drawn as SVG from /countries.geojson, which is loaded only when this shows.
 */
const props = defineProps<{
  /** ISO 3166 alpha-3 codes of the countries to light. */
  isoCodes: string[]
  /** Country names, for the description read out by screen readers. */
  countryNames: string[]
}>()

const R = 100
const shapes = ref<CountryShape[]>([])
const failed = ref(false)

onMounted(async () => {
  try {
    const res = await fetch('/countries.geojson')
    if (!res.ok) throw new Error(`HTTP ${res.status}`)
    const json = await res.json() as { features: Array<{ properties: { iso_a3?: string }, geometry: { type: string, coordinates: unknown } }> }
    shapes.value = json.features.map(f => ({ iso: (f.properties.iso_a3 ?? '').toUpperCase(), rings: geometryRings(f.geometry) }))
  } catch (err) {
    // The list beside it says everything this picture does; it can go quietly.
    console.error('[saved] could not load the country outlines:', err)
    failed.value = true
  }
})

const lit = computed(() => new Set(props.isoCodes.map(c => c.toUpperCase())))
const centre = computed(() => viewCentre(
  shapes.value.filter(s => lit.value.has(s.iso)).map(countryCentre).filter((c): c is [number, number] => !!c)
))
const land = computed(() => ringsPath(shapes.value.filter(s => !lit.value.has(s.iso)).flatMap(s => s.rings), centre.value, R))
const saved = computed(() => ringsPath(shapes.value.filter(s => lit.value.has(s.iso)).flatMap(s => s.rings), centre.value, R))
const description = computed(() =>
  props.countryNames.length ? `Globe with the countries of your saves lit: ${props.countryNames.join(', ')}.` : 'Globe'
)
</script>

<template>
  <svg
    v-if="!failed"
    class="saved-globe"
    viewBox="-2 -2 204 204"
    role="img"
    :aria-label="description"
  >
    <defs>
      <radialGradient
        id="saved-globe-shade"
        cx="38%"
        cy="32%"
        r="75%"
      >
        <stop
          offset="0"
          class="saved-globe__light"
        />
        <stop
          offset="1"
          class="saved-globe__dark"
        />
      </radialGradient>
    </defs>
    <circle
      cx="100"
      cy="100"
      r="100"
      fill="url(#saved-globe-shade)"
      class="saved-globe__rim"
    />
    <path
      :d="land"
      class="saved-globe__land"
    />
    <path
      :d="saved"
      class="saved-globe__saved"
    />
  </svg>
</template>

<style scoped>
.saved-globe {
  display: block;
  width: 100%;
  height: auto;
  aspect-ratio: 1;
}

.saved-globe__light {
  stop-color: var(--color-surface-3);
}

.saved-globe__dark {
  stop-color: var(--color-surface);
}

.saved-globe__rim {
  stroke: var(--color-border-light);
  stroke-width: 0.8;
}

.saved-globe__land,
.saved-globe__saved {
  fill-rule: evenodd;
}

.saved-globe__land {
  fill: var(--color-border-light);
  stroke: var(--color-space-700);
  stroke-width: 0.3;
}

.saved-globe__saved {
  fill: var(--color-aurora);
  stroke: var(--color-accent-soft);
  stroke-width: 0.3;
}
</style>
