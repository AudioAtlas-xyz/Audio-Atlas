<template>
  <div
    ref="globeDiv"
    class="globe"
    :class="{ 'globe--locked': !introComplete }"
  />
</template>

<script setup>
import { ref, onMounted, onBeforeUnmount, watch } from 'vue'

const { api } = useApi()

defineOptions({
  name: 'AudioGlobe'
})

const globeDiv = ref(null)
let globeInstance = null
let resizeObserver = null
let lastPovKey = ''
let lastWidth = 0
let lastHeight = 0
let highlightSet = null
// Re-applies colours after the highlight changes; set once the globe exists.
let restyle = null

const props = defineProps({
  introComplete: {
    type: Boolean,
    default: true
  },
  initialPointOfView: {
    type: Object,
    default: () => ({
      lat: 0,
      lng: 0,
      altitude: 2.5
    })
  },
  globeOffset: {
    type: Array,
    default: () => [0, 0]
  },
  pointOfView: {
    type: Object,
    default: null
  },
  introSpinSpeed: {
    type: Number,
    default: 0.4
  },
  /**
   * Optional wide point of view to arrive from. When set, the globe mounts at
   * this POV and eases to its settled one — but stays fully interactive the
   * whole time, and the tween is abandoned the moment the user touches it.
   *
   * This is deliberately NOT a gate: the landing page previously blocked all
   * interaction until a scroll intro completed, which is exactly the friction
   * this replaces.
   */
  introEase: {
    type: Object,
    default: null
  },
  /**
   * ISO A3 codes to pick out, such as a continent's countries. Every other
   * country is dimmed. Null shows the whole globe as usual.
   */
  highlight: {
    type: Array,
    default: null
  },
  /**
   * A point of view to fly to. Pass a new object each time: the same
   * continent picked twice flies there again even after the visitor has
   * turned the globe away from it.
   */
  focus: {
    type: Object,
    default: null
  }
})

const emit = defineEmits(['country-click'])

const INTRO_EASE_MS = 900
const OFFSET_EASE_MS = 450
let offsetFrame = null

// Teardown for the intro-ease listeners; null when no ease is pending.
let endIntroEase = null

const prefersReducedMotion = () =>
  typeof window !== 'undefined'
  && window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches === true

/**
 * Eases the camera from `fromPov` to `toPov` without ever disabling input.
 *
 * Cancellation has to live here rather than in the page: aborting means
 * freezing the camera wherever it currently is, and only this component can
 * read that from the globe instance.
 */
const runIntroEase = (fromPov, toPov) => {
  if (!globeInstance) return

  // Respect reduced motion — jump straight to the settled view.
  if (prefersReducedMotion()) {
    globeInstance.pointOfView(toPov, 0)
    return
  }

  globeInstance.pointOfView(fromPov, 0)

  const abort = () => {
    endIntroEase?.()

    // Freeze wherever the camera got to, so the tween doesn't fight the user.
    const current = globeInstance?.pointOfView?.()
    if (current) {
      globeInstance.pointOfView(current, 0)
      lastPovKey = povKey(current)
    }
  }

  endIntroEase = () => {
    endIntroEase = null
    globeDiv.value?.removeEventListener('pointerdown', abort)
    globeDiv.value?.removeEventListener('wheel', abort)
    window.removeEventListener('keydown', abort)
  }

  globeDiv.value?.addEventListener('pointerdown', abort, { once: true, passive: true })
  globeDiv.value?.addEventListener('wheel', abort, { once: true, passive: true })
  window.addEventListener('keydown', abort, { once: true })

  // One frame so the starting POV is applied before the tween begins.
  requestAnimationFrame(() => {
    if (!globeInstance || !endIntroEase) return
    globeInstance.pointOfView(toPov, INTRO_EASE_MS)

    // Stop listening once the tween has finished on its own.
    setTimeout(() => endIntroEase?.(), INTRO_EASE_MS)
  })
}

const setInteractionEnabled = (enabled) => {
  const controls = globeInstance?.controls?.()
  if (controls) {
    controls.enabled = true
    controls.autoRotate = !enabled
    controls.autoRotateSpeed = props.introSpinSpeed
  }

  globeInstance?.enablePointerInteraction?.(enabled)
}

const povKey = pov => `${pov.lat}|${pov.lng}|${pov.altitude}`

/**
 * The globe takes its colours from the theme tokens in main.css, read at
 * mount, so a theme change reaches it too. three.js needs literal colours,
 * which is why they are resolved here rather than passed as var(--…).
 */
const themeColour = (name, fallback) => {
  const value = getComputedStyle(document.documentElement).getPropertyValue(`--color-${name}`).trim()
  return value || fallback
}

const hexToRgb = (hex) => {
  const h = hex.replace('#', '')
  const full = h.length === 3 ? h.split('').map(c => c + c).join('') : h.slice(0, 6)
  return [0, 2, 4].map(i => parseInt(full.slice(i, i + 2), 16))
}

/** Blend two hex colours; t = 0 gives `from`, 1 gives `to`. */
const mix = (from, to, t) => {
  const a = hexToRgb(from)
  const b = hexToRgb(to)
  return '#' + a.map((v, i) => Math.round(v + (b[i] - v) * t).toString(16).padStart(2, '0')).join('')
}

const escapeHtml = value => String(value).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', '\'': '&#39;' })[c])

/** Six steps from "no genres documented" to "20 or more". */
const genreStep = (count) => {
  if (count <= 0) return 0
  if (count <= 2) return 1
  if (count <= 5) return 2
  if (count <= 10) return 3
  if (count <= 20) return 4
  return 5
}

const RETRY_DELAYS_MS = [2000, 4000, 8000]

async function fetchGlobeData() {
  const [countriesRes, centroidsRes, genreCounts] = await Promise.all([
    fetch('/countries.geojson'),
    fetch('/tiny-country-markers.json'),
    api('/countries')
  ])
  const countries = await countriesRes.json()
  const tinyCountries = await centroidsRes.json()
  return { countries, tinyCountries, genreCounts }
}

onMounted(async () => {
  // Fire both in parallel: module load + data fetch
  const globeImport = import('globe.gl')

  let data = null
  for (let attempt = 0; attempt <= RETRY_DELAYS_MS.length; attempt++) {
    try {
      data = await fetchGlobeData()
      break
    }
    catch (err) {
      if (attempt < RETRY_DELAYS_MS.length) {
        await new Promise(resolve => setTimeout(resolve, RETRY_DELAYS_MS[attempt]))
        if (!globeDiv.value) return
      }
      else {
        console.error('[Globe] Failed to load data after retries:', err)
        return
      }
    }
  }

  const [Globe, THREE] = await Promise.all([
    globeImport.then(m => m.default),
    import('three')
  ])

  const { countries, tinyCountries, genreCounts } = data

  const polygonAltitude = 0.006
  const hoverPolygonAltitude = 0.016

  const getCountryIso = feature => feature.properties.iso_a3
  const getCountryName = feature => feature.properties.admin ?? feature.properties.name
  const getCountryGenreCount = (feature) => {
    const iso = getCountryIso(feature)
    return countryGenreCount.get(iso) ?? 0
  }

  const countryGenreCount = new Map(Object.entries(genreCounts))

  const features = countries.features.filter((f) => {
    const iso = getCountryIso(f)
    return iso && iso !== 'ATA' && iso !== 'ATF' && iso !== '-99'
  })

  // Countries are shaded by how many genres are documented for them: the
  // more music, the closer to the accent colour. Colour carries meaning, so a
  // visitor can see where the music is at a glance.
  const ocean = themeColour('surface-3', '#272522')
  const land = themeColour('border-light', '#3b3733')
  const accent = themeColour('aurora', '#ff5b3a')
  const outline = themeColour('bg', '#121110')
  const ink = themeColour('ink', '#eeeae3')
  const steps = [0, 0.16, 0.32, 0.5, 0.72, 1].map(t => mix(land, accent, t))

  // Outside the highlighted set, colours sink most of the way into the ocean.
  const isDimmed = iso => highlightSet !== null && !highlightSet.has(iso)
  const shade = (colour, iso) => (isDimmed(iso) ? mix(colour, ocean, 0.7) : colour)

  const capColour = feat => shade(steps[genreStep(getCountryGenreCount(feat))], getCountryIso(feat))
  const hoverColour = feat => mix(capColour(feat), ink, 0.35)

  const tooltip = (name, count) => {
    const detail = count > 0
      ? `${count} ${count === 1 ? 'genre' : 'genres'} · click to listen`
      : 'No genres yet · click to add one'
    return `<div class="globe-tip"><strong>${escapeHtml(name)}</strong><span>${detail}</span></div>`
  }

  // Where the globe should end up, and where it should arrive from. Without an
  // introEase these are the same, so the globe simply starts settled.
  // A continent already picked (a shared link) is where the globe settles.
  const settlePov = props.focus ?? props.pointOfView ?? props.initialPointOfView
  const mountPov = props.introEase ?? settlePov
  lastPovKey = povKey(settlePov)

  const emitCountryClick = (country) => {
    emit('country-click', country)
  }

  // Size the canvas to its container now. globe.gl's own default size is the
  // window size at the moment its module first loaded, so a globe created
  // later (coming back to the home page after the window was resized or moved
  // to a bigger screen) would otherwise keep the old, smaller size, and the
  // resize observer below sees no change to correct.
  lastWidth = globeDiv.value.clientWidth || window.innerWidth
  lastHeight = globeDiv.value.clientHeight || window.innerHeight

  globeInstance = Globe()(globeDiv.value)
    .width(lastWidth)
    .height(lastHeight)
    .backgroundColor('rgba(0,0,0,0)')
    .showAtmosphere(false)
    .lineHoverPrecision(0)
    .polygonsData(features)
    .polygonAltitude(polygonAltitude)
    .polygonCapCurvatureResolution(4)
    .polygonCapColor(capColour)
    .polygonSideColor(() => outline)
    .polygonStrokeColor(() => outline)
    .polygonLabel(feature => tooltip(getCountryName(feature), getCountryGenreCount(feature)))
    .pointsData(tinyCountries)
    .pointLat(d => d.lat)
    .pointLng(d => d.lng)
    .pointAltitude(0.007)
    .pointRadius(0.26)
    .pointResolution(8)
    .pointColor(d => shade(steps[genreStep(countryGenreCount.get(d.iso_a3) ?? 0)], d.iso_a3))
    .pointLabel(d => tooltip(d.name, countryGenreCount.get(d.iso_a3) ?? 0))
    .onPolygonHover((hoverD) => {
      globeInstance
        .polygonAltitude(d => (d === hoverD ? hoverPolygonAltitude : polygonAltitude))
        .polygonCapColor(d =>
          d === hoverD ? hoverColour(d) : capColour(d)
        )
    })
    .onPolygonClick((feature) => {
      emitCountryClick({
        name: getCountryName(feature),
        isoA3: getCountryIso(feature)
      })
    })
    .onPointClick((d) => {
      emitCountryClick({
        name: d.name,
        isoA3: d.iso_a3
      })
    })
    .polygonsTransitionDuration(250)
    .pointsTransitionDuration(0)
    .pointOfView(mountPov)
    .globeOffset(props.globeOffset)

  setInteractionEnabled(props.introComplete)

  restyle = () => {
    globeInstance
      ?.polygonCapColor(capColour)
      .pointColor(d => shade(steps[genreStep(countryGenreCount.get(d.iso_a3) ?? 0)], d.iso_a3))
  }

  if (props.introEase) {
    runIntroEase(mountPov, settlePov)
  }

  // A matte ocean: no photo texture, no shine, no glow.
  const globeMaterial = globeInstance.globeMaterial()
  globeMaterial.color = new THREE.Color(ocean)
  globeMaterial.emissive = new THREE.Color(ocean)
  globeMaterial.emissiveIntensity = 0.35
  globeMaterial.specular = new THREE.Color('#000000')
  globeMaterial.shininess = 0
  globeMaterial.needsUpdate = true

  // Only resize when dimensions actually changed to avoid infinite loops.
  // ResizeObserver fires when we call .width()/.height(), so without
  // this guard it would trigger itself endlessly.
  resizeObserver = new ResizeObserver(() => {
    if (!globeInstance || !globeDiv.value) return

    const w = globeDiv.value.clientWidth
    const h = globeDiv.value.clientHeight

    if (w === lastWidth && h === lastHeight) return

    lastWidth = w
    lastHeight = h
    globeInstance.width(w)
    globeInstance.height(h)
  })
  resizeObserver.observe(globeDiv.value)
})

onBeforeUnmount(() => {
  endIntroEase?.()
  if (offsetFrame) cancelAnimationFrame(offsetFrame)
  restyle = null
  resizeObserver?.disconnect()
  globeInstance?.pauseAnimation?.()
})

watch(
  () => props.highlight,
  (highlight) => {
    highlightSet = highlight ? new Set(highlight) : null
    restyle?.()
  },
  { immediate: true }
)

watch(
  () => props.focus,
  (focus) => {
    if (!focus || !globeInstance) return
    endIntroEase?.()
    globeInstance.pointOfView(focus, prefersReducedMotion() ? 0 : 1000)
    lastPovKey = povKey(focus)
  }
)

watch(
  () => props.introComplete,
  (introComplete) => {
    setInteractionEnabled(introComplete)
  }
)

watch(
  () => props.globeOffset,
  (globeOffset) => {
    if (!globeInstance) return
    // Slides rather than jumps, as the globe makes room for a panel.
    const from = globeInstance.globeOffset?.() ?? [0, 0]
    const to = [globeOffset[0] ?? 0, globeOffset[1] ?? 0]
    if (offsetFrame) cancelAnimationFrame(offsetFrame)
    if (prefersReducedMotion()) {
      globeInstance.globeOffset(to)
      return
    }
    const start = performance.now()
    const step = (now) => {
      const t = Math.min(1, (now - start) / OFFSET_EASE_MS)
      const e = 1 - (1 - t) ** 3
      globeInstance?.globeOffset([from[0] + (to[0] - from[0]) * e, from[1] + (to[1] - from[1]) * e])
      offsetFrame = t < 1 ? requestAnimationFrame(step) : null
    }
    offsetFrame = requestAnimationFrame(step)
  },
  { deep: true }
)

watch(
  () => props.pointOfView,
  (pointOfView) => {
    if (!pointOfView || !globeInstance) {
      return
    }

    const key = povKey(pointOfView)

    if (key === lastPovKey) {
      return
    }

    lastPovKey = key

    const transitionMs = props.introComplete ? 600 : 0
    globeInstance.pointOfView(pointOfView, transitionMs)
  },
  { deep: true }
)
</script>

<style scoped>
.globe {
  width: 100%;
  height: 100%;
}

.globe--locked {
  pointer-events: none;
}
</style>
