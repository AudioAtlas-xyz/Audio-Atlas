/**
 * A small orthographic ("globe seen from space") projection for flat SVG
 * drawings, such as the Saved page's map of saved countries. No dependencies.
 */

export type Ring = Array<[number, number]>
export interface CountryShape {
  iso: string
  rings: Ring[]
}

const RAD = Math.PI / 180

/** Centre of a country's outline: the middle of its largest ring's bounding box. */
export function countryCentre(shape: CountryShape): [number, number] | null {
  let best: Ring | null = null
  for (const r of shape.rings) if (!best || r.length > best.length) best = r
  if (!best?.length) return null
  const lons = best.map(p => p[0])
  const lats = best.map(p => p[1])
  return [(Math.min(...lons) + Math.max(...lons)) / 2, (Math.min(...lats) + Math.max(...lats)) / 2]
}

/** Where to turn the globe so all the points are as near the middle as possible. */
export function viewCentre(points: Array<[number, number]>, fallback: [number, number] = [10, 15]): [number, number] {
  if (!points.length) return fallback
  // Average on the sphere, so Fiji and Samoa (either side of 180°) meet in the Pacific.
  let x = 0, y = 0, z = 0
  for (const [lon, lat] of points) {
    x += Math.cos(lat * RAD) * Math.cos(lon * RAD)
    y += Math.cos(lat * RAD) * Math.sin(lon * RAD)
    z += Math.sin(lat * RAD)
  }
  const len = Math.hypot(x, y, z)
  if (len < 1e-6) return fallback
  return [Math.atan2(y, x) / RAD, Math.asin(z / len) / RAD]
}

/**
 * SVG path data for rings on a globe of radius `r` centred at (`r`, `r`),
 * turned to face `centre`. Points on the far side are pulled onto the rim, so
 * a country cut by the horizon is drawn up to it.
 */
export function ringsPath(rings: Ring[], centre: [number, number], r: number): string {
  const l0 = centre[0] * RAD
  const p0 = centre[1] * RAD
  const sinP0 = Math.sin(p0)
  const cosP0 = Math.cos(p0)
  let d = ''
  for (const ring of rings) {
    let anyVisible = false
    let part = ''
    let last: [number, number] | null = null
    for (const [lon, lat] of ring) {
      const l = lon * RAD
      const p = lat * RAD
      const cosC = sinP0 * Math.sin(p) + cosP0 * Math.cos(p) * Math.cos(l - l0)
      let x = Math.cos(p) * Math.sin(l - l0)
      let y = cosP0 * Math.sin(p) - sinP0 * Math.cos(p) * Math.cos(l - l0)
      if (cosC < 0) {
        const n = Math.hypot(x, y) || 1
        x /= n
        y /= n
      } else {
        anyVisible = true
      }
      const px = r + r * x
      const py = r - r * y
      if (last && Math.abs(px - last[0]) + Math.abs(py - last[1]) < 0.6) continue
      part += `${part ? 'L' : 'M'}${px.toFixed(1)},${py.toFixed(1)}`
      last = [px, py]
    }
    if (anyVisible && part) d += `${part}Z`
  }
  return d
}

/** Rings of a GeoJSON Polygon or MultiPolygon, outer and holes alike. */
export function geometryRings(geometry: { type: string, coordinates: unknown } | null | undefined): Ring[] {
  if (!geometry) return []
  if (geometry.type === 'Polygon') return geometry.coordinates as Ring[]
  if (geometry.type === 'MultiPolygon') return (geometry.coordinates as Ring[][]).flat()
  return []
}
