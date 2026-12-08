import { describe, expect, it } from 'vitest'
import { countryPath } from '~/utils/genreSlug'
import { geographyTrail, groupingPath } from '~/utils/geography'

const ghana = { name: 'Ghana', region: 'Western Africa', continent: 'Africa' }
const nigeria = { name: 'Nigeria', region: 'Western Africa', continent: 'Africa' }
const kenya = { name: 'Kenya', region: 'Eastern Africa', continent: 'Africa' }
const jamaica = { name: 'Jamaica', region: 'Caribbean', continent: 'North America' }
const brazil = { name: 'Brazil', region: 'South America', continent: 'South America' }

describe('geographyTrail', () => {
  it('gives one country its continent, region and own page', () => {
    expect(geographyTrail([ghana], countryPath)).toEqual([
      { label: 'Africa', to: '/browse/Africa' },
      { label: 'Western Africa', to: '/browse/Western%20Africa' },
      { label: 'Ghana', to: '/country/ghana' }
    ])
  })

  it('stops at the region shared by several countries', () => {
    expect(geographyTrail([ghana, nigeria], countryPath).map(t => t.label)).toEqual(['Africa', 'Western Africa'])
  })

  it('stops at the continent when the regions differ', () => {
    expect(geographyTrail([ghana, kenya], countryPath).map(t => t.label)).toEqual(['Africa'])
  })

  it('gives nothing when the continents differ, or there are no countries', () => {
    expect(geographyTrail([ghana, jamaica], countryPath)).toEqual([])
    expect(geographyTrail([], countryPath)).toEqual([])
  })

  it('does not repeat a region named after its continent', () => {
    expect(geographyTrail([brazil], countryPath).map(t => t.label)).toEqual(['South America', 'Brazil'])
  })

  it('gives nothing for a country with no continent on record', () => {
    expect(geographyTrail([{ name: 'Atlantis' }], countryPath)).toEqual([])
  })
})

describe('groupingPath', () => {
  it('encodes the name as the API spells it', () => {
    expect(groupingPath('South-eastern Asia')).toBe('/browse/South-eastern%20Asia')
  })
})
