import { describe, it, expect } from 'vitest'
import {
  buildCountryColors,
  hueForIso,
  BRAND_HUE_START,
  BRAND_HUE_END
} from '~/utils/globeColors'

const parseHsla = (c: string) => {
  const m = c.match(/hsla\(\s*([\d.]+),\s*([\d.]+)%,\s*([\d.]+)%,\s*([\d.]+)\s*\)/)
  if (!m) throw new Error(`not an hsla string: ${c}`)
  return { h: +m[1], s: +m[2], l: +m[3], a: +m[4] }
}

describe('hueForIso', () => {
  it('is deterministic', () => {
    expect(hueForIso('BRA')).toBe(hueForIso('BRA'))
  })

  it('stays inside the brand hue arc for any code', () => {
    const codes = ['USA', 'BRA', 'JPN', 'FRA', 'KEN', 'AUS', 'IND', 'ZAF', 'MEX', 'GBR']
    for (const iso of codes) {
      const h = hueForIso(iso)
      expect(h).toBeGreaterThanOrEqual(BRAND_HUE_START)
      expect(h).toBeLessThan(BRAND_HUE_END)
    }
  })

  it('separates most countries onto different hues', () => {
    const hues = ['USA', 'BRA', 'JPN', 'FRA', 'KEN', 'AUS'].map(iso => hueForIso(iso))
    expect(new Set(hues).size).toBeGreaterThan(3)
  })
})

describe('buildCountryColors', () => {
  const counts = new Map<string, number>([['USA', 40], ['BRA', 10], ['FRA', 1]])
  const isos = ['USA', 'BRA', 'FRA', 'KEN'] // KEN missing from counts -> treated as 0

  it('returns a base/hover pair for every iso passed', () => {
    const colors = buildCountryColors(counts, isos)
    for (const iso of isos) {
      const c = colors.get(iso)
      expect(c?.base).toMatch(/^hsla\(/)
      expect(c?.hover).toMatch(/^hsla\(/)
    }
  })

  it('renders a country with no genres as the quiet zero state', () => {
    const ken = buildCountryColors(counts, isos).get('KEN')
    expect(ken).toBeDefined()
    const { s, a } = parseHsla(ken!.base)
    expect(s).toBeLessThanOrEqual(12)
    expect(a).toBeCloseTo(0.32, 2)
  })

  it('makes a richer catalogue more saturated and more opaque than a sparse one', () => {
    const colors = buildCountryColors(counts, isos)
    const usa = parseHsla(colors.get('USA')!.base)
    const fra = parseHsla(colors.get('FRA')!.base)
    expect(usa.s).toBeGreaterThan(fra.s)
    expect(usa.a).toBeGreaterThan(fra.a)
  })

  it('gives hover more presence than base for the same country', () => {
    const c = buildCountryColors(counts, isos).get('USA')!
    expect(parseHsla(c.hover).a).toBeGreaterThan(parseHsla(c.base).a)
  })

  it('is pure - same inputs, same output', () => {
    expect(buildCountryColors(counts, isos)).toEqual(buildCountryColors(counts, isos))
  })
})
