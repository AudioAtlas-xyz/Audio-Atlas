/**
 * "Take me somewhere": the helpers behind the first-visit button and the
 * Surprise me chip on the globe.
 *
 * The pick is a country first, then a genre within it. Picking uniformly from
 * all genres would land on the United States or the United Kingdom about one
 * time in five, since they hold a fifth of the catalogue; picking a country
 * spreads first impressions across the whole map.
 */

/** A country needs at least this many genres to be a surprise worth landing on. */
export const MIN_SURPRISE_GENRES = 3

/**
 * A random ISO A3 code among countries with at least `MIN_SURPRISE_GENRES`
 * genres, leaving out `exclude` (the country already open, ones already
 * tried). `null` when none is left.
 */
export function pickSurpriseCountry(
  genreCounts: Record<string, number>,
  exclude: Iterable<string> = [],
  random: () => number = Math.random
): string | null {
  const skip = new Set([...exclude].map(code => code.toUpperCase()))
  const candidates = Object.entries(genreCounts)
    .filter(([code, count]) => /^[A-Za-z]{3}$/.test(code) && count >= MIN_SURPRISE_GENRES && !skip.has(code.toUpperCase()))
    .map(([code]) => code.toUpperCase())
    .sort()
  if (!candidates.length) return null
  return candidates[Math.min(candidates.length - 1, Math.floor(random() * candidates.length))] ?? null
}

type Position = [number, number, ...number[]]
type Geometry
  = | { type: 'Polygon', coordinates: Position[][] }
    | { type: 'MultiPolygon', coordinates: Position[][][] }

/**
 * Where to point the globe for a country: the middle of its largest piece of
 * land, so France centres on Europe rather than on French Guiana, and a
 * country that crosses the 180th meridian (Fiji, Russia) is not centred on the
 * far side of the world.
 */
export function countryCentre(geometry: Geometry | null | undefined): { lat: number, lng: number } | null {
  if (!geometry) return null
  const polygons = geometry.type === 'Polygon' ? [geometry.coordinates] : geometry.type === 'MultiPolygon' ? geometry.coordinates : []

  let best: { lat: number, lng: number, area: number } | null = null
  for (const polygon of polygons) {
    const ring = polygon[0]
    if (!ring?.length) continue
    const lats = ring.map(p => p[1])
    let lngs = ring.map(p => p[0])
    // A ring that spans more than half the world crosses the antimeridian.
    if (Math.max(...lngs) - Math.min(...lngs) > 180) lngs = lngs.map(lng => (lng < 0 ? lng + 360 : lng))
    const [minLat, maxLat] = [Math.min(...lats), Math.max(...lats)]
    const [minLng, maxLng] = [Math.min(...lngs), Math.max(...lngs)]
    const area = (maxLat - minLat) * (maxLng - minLng)
    if (!best || area > best.area) {
      let lng = (minLng + maxLng) / 2
      if (lng > 180) lng -= 360
      best = { lat: (minLat + maxLat) / 2, lng, area }
    }
  }
  return best && { lat: best.lat, lng: best.lng }
}
