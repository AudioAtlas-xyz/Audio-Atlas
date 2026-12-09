import { describe, expect, it } from 'vitest'
import { countryCentre, pickSurpriseCountry } from '../app/utils/surprise'

describe('pickSurpriseCountry', () => {
  const counts = { GHA: 10, FIN: 0, VAT: 1, PRT: 10, COL: 15, MNE: 2 }

  it('only picks countries with at least three genres', () => {
    const picks = new Set(Array.from({ length: 20 }, (_, i) => pickSurpriseCountry(counts, [], () => i / 20)))
    expect([...picks].sort()).toEqual(['COL', 'GHA', 'PRT'])
  })

  it('leaves out excluded countries, whatever their case', () => {
    expect(pickSurpriseCountry(counts, ['col', 'GHA'], () => 0.99)).toBe('PRT')
  })

  it('returns null when nothing is left, rather than a country to land on', () => {
    expect(pickSurpriseCountry(counts, ['COL', 'GHA', 'PRT'])).toBeNull()
    expect(pickSurpriseCountry({})).toBeNull()
  })

  it('ignores keys that are not ISO A3 codes', () => {
    expect(pickSurpriseCountry({ '-99': 40, 'GHA': 3 }, [], () => 0)).toBe('GHA')
  })
})

describe('countryCentre', () => {
  it('centres on the largest piece of a country', () => {
    const centre = countryCentre({
      type: 'MultiPolygon',
      coordinates: [
        [[[-54, 2], [-52, 2], [-52, 5], [-54, 5], [-54, 2]]],
        [[[-5, 42], [8, 42], [8, 51], [-5, 51], [-5, 42]]]
      ]
    })
    expect(centre).toEqual({ lat: 46.5, lng: 1.5 })
  })

  it('handles a country that crosses the 180th meridian', () => {
    const centre = countryCentre({
      type: 'Polygon',
      coordinates: [[[177, -19], [179.9, -19], [-179.9, -16], [-178, -16], [177, -19]]]
    })
    expect(centre!.lat).toBeCloseTo(-17.5)
    expect(Math.abs(centre!.lng)).toBeGreaterThan(178)
  })

  it('returns null without a shape', () => {
    expect(countryCentre(null)).toBeNull()
  })
})
