export interface CountryColor {
  base: string
  hover: string
}

/**
 * The globe's palette is confined to this hue arc so hashed country hues stay
 * on-brand (teal → periwinkle → magenta → pink, per the accents in main.css)
 * and never wander into the muddy yellow/orange band or clash with the cyan
 * atmosphere.
 */
export const BRAND_HUE_START = 160
export const BRAND_HUE_END = 350

/**
 * Colour used when a feature has no entry in the colour map at all (an ISO code
 * the build never saw). Matches the "no genres" zero state but on a neutral hue.
 */
export const UNKNOWN_COUNTRY_COLOR: CountryColor = {
  base: 'hsla(220, 10%, 38%, 0.30)',
  hover: 'hsla(220, 28%, 54%, 0.58)'
}

/**
 * Deterministic hue for a country, stable across reloads. A country keeps its
 * colour between sessions, which is what makes the globe feel like a map rather
 * than a lava lamp.
 */
export function hueForIso(
  iso: string,
  start: number = BRAND_HUE_START,
  end: number = BRAND_HUE_END
): number {
  let h = 0
  for (let i = 0; i < iso.length; i++) {
    h = (h * 31 + iso.charCodeAt(i)) >>> 0
  }
  return start + (h % (end - start))
}

/* --- warm-tip highlight -----------------------------------------------------
 * As a country's catalogue fills in, its hue is rotated the "warm way" round
 * the wheel — up through blue, magenta and red into gold — so the densest
 * countries read as bright yellow highlights against the cooler field. This is
 * a classic cold→hot heatmap ramp bolted onto the per-country identity hue.
 *
 * This whole block is optional. To drop the yellow: delete WARM_HUE / WARM_START
 * / smoothstep / warmedHue, and use `identityHue` in place of `hue` in the
 * populated branch of buildCountryColors below.
 */
const WARM_HUE = 50 // gold the very densest countries land on
const WARM_START = 0.6 // genre-density (0..1, sqrt-scaled) where warming kicks in

function smoothstep(edge0: number, edge1: number, x: number): number {
  const f = Math.min(1, Math.max(0, (x - edge0) / (edge1 - edge0)))
  return f * f * (3 - 2 * f)
}

function warmedHue(identityHue: number, t: number): number {
  const f = smoothstep(WARM_START, 1, t)
  // The target sits a full turn ahead of identityHue, so the interpolation
  // always travels forward through magenta/red and never back through green.
  const target = WARM_HUE + 360
  return (identityHue + (target - identityHue) * f) % 360
}
/* ------------------------------------------------------------------------- */

/**
 * Builds a stable per-country { base, hover } colour pair keyed by ISO A3 code.
 *
 * Hue encodes identity (hashed from the ISO code), then warms toward gold as the
 * genre count climbs. Saturation, lightness and opacity also scale with the
 * count: an empty country is a quiet desaturated wash, a rich one glows. The
 * ramp is sqrt, not linear, because genre counts are heavily skewed — a linear
 * ramp collapses the long tail of 1-3 genre countries into one shade.
 */
export function buildCountryColors(
  genreCountByIso: Map<string, number>,
  isoCodes: readonly string[]
): Map<string, CountryColor> {
  const colors = new Map<string, CountryColor>()

  let maxCount = 1
  for (const iso of isoCodes) {
    maxCount = Math.max(maxCount, genreCountByIso.get(iso) ?? 0)
  }

  for (const iso of isoCodes) {
    const count = genreCountByIso.get(iso) ?? 0
    const identityHue = hueForIso(iso)

    if (count === 0) {
      colors.set(iso, {
        base: `hsla(${identityHue}, 12%, 40%, 0.32)`,
        hover: `hsla(${identityHue}, 30%, 55%, 0.60)`
      })
      continue
    }

    const t = Math.sqrt(count / maxCount) // 0..1
    const hue = warmedHue(identityHue, t)

    const sat = 45 + t * 45 // 45% -> 90%
    const light = 40 + t * 18 + smoothstep(WARM_START, 1, t) * 12 // +12 at the warm tip
    const alpha = 0.45 + t * 0.30 // 0.45 -> 0.75

    colors.set(iso, {
      base: `hsla(${hue}, ${sat.toFixed(1)}%, ${light.toFixed(1)}%, ${alpha.toFixed(3)})`,
      hover: `hsla(${hue}, ${Math.min(sat + 15, 100).toFixed(1)}%, ${Math.min(light + 14, 82).toFixed(1)}%, ${Math.min(alpha + 0.15, 0.95).toFixed(3)})`
    })
  }

  return colors
}
