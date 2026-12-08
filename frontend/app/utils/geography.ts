/**
 * Continents and regions: the names the API uses, their browse pages, and the
 * trail from a continent down to a country used by breadcrumbs.
 *
 * Names must match the API's continent and region values exactly: a browse
 * page is addressed by the name itself (/browse/Western%20Africa).
 */

/** The API's continent values, in the order they are offered to visitors. */
export const CONTINENTS = ['Africa', 'Asia', 'Europe', 'North America', 'South America', 'Oceania'] as const

/** Site-relative path of a continent's or region's browse page. */
export function groupingPath(name: string): string {
  return `/browse/${encodeURIComponent(name)}`
}

/**
 * Where the globe looks when a continent is picked. Altitude is in globe radii:
 * lower is closer, so Europe, being small, gets the closest view.
 */
export const CONTINENT_VIEWS: Record<string, { lat: number, lng: number, altitude: number }> = {
  'Africa': { lat: 4, lng: 18, altitude: 1.9 },
  'Asia': { lat: 32, lng: 92, altitude: 2.1 },
  'Europe': { lat: 52, lng: 14, altitude: 1.5 },
  'North America': { lat: 32, lng: -92, altitude: 2.0 },
  'South America': { lat: -18, lng: -60, altitude: 1.9 },
  'Oceania': { lat: -18, lng: 152, altitude: 2.0 }
}

/**
 * Other names people type for a region, so a search for "West Africa" or
 * "Middle East" finds the region the catalogue calls something else.
 */
export const REGION_ALIASES: Record<string, string[]> = {
  'Western Africa': ['West Africa'],
  'Eastern Africa': ['East Africa'],
  'Northern Africa': ['North Africa', 'Maghreb'],
  'Middle Africa': ['Central Africa'],
  'Eastern Asia': ['East Asia'],
  'Southern Asia': ['South Asia'],
  'South-eastern Asia': ['Southeast Asia', 'South East Asia'],
  'Western Asia': ['Middle East', 'West Asia'],
  'Eastern Europe': ['East Europe'],
  'Western Europe': ['West Europe'],
  'Northern Europe': ['Scandinavia', 'Nordic countries'],
  'Southern Europe': ['Mediterranean'],
  'Northern America': ['USA and Canada'],
  'Caribbean': ['West Indies', 'Antilles'],
  'Australia and New Zealand': ['Australasia'],
  'Polynesia': ['Pacific Islands'],
  'Melanesia': ['Pacific Islands'],
  'Micronesia': ['Pacific Islands']
}

export interface TrailItem {
  label: string
  to: string
}

interface Located {
  name: string
  region?: string | null
  continent?: string | null
}

/**
 * Continent, then region, then country, as far as they are shared by every
 * place given. One country gives its whole trail; a genre from Ghana and
 * Nigeria gives "Africa > Western Africa"; one from Ghana and Jamaica gives
 * nothing, because they share no continent.
 *
 * A region named the same as its continent ("South America") is not repeated.
 */
export function geographyTrail(places: Located[], countryPath: (c: { name: string }) => string): TrailItem[] {
  if (!places.length) return []
  const first = places[0]!
  const continent = first.continent?.trim()
  if (!continent || places.some(p => p.continent?.trim() !== continent)) return []

  const trail: TrailItem[] = [{ label: continent, to: groupingPath(continent) }]

  const region = first.region?.trim()
  if (!region || places.some(p => p.region?.trim() !== region)) return trail
  if (region !== continent) trail.push({ label: region, to: groupingPath(region) })

  if (places.length === 1) trail.push({ label: first.name, to: countryPath(first) })
  return trail
}
