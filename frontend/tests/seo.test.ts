import { describe, expect, it } from 'vitest'
import { MIN_INDEXABLE_DESCRIPTION_LENGTH, hasIndexableDescription, listNames, sameAsLinks, toMetaDescription } from '~/utils/seo'

describe('toMetaDescription', () => {
  it('leaves short text alone apart from whitespace', () => {
    expect(toMetaDescription('  Highlife   from\nGhana. ')).toBe('Highlife from Ghana.')
  })

  it('cuts long text at a word boundary with an ellipsis', () => {
    const out = toMetaDescription('word '.repeat(60), 50)
    expect(out.length).toBeLessThanOrEqual(50)
    expect(out.endsWith('word…')).toBe(true)
  })

  it('handles missing text', () => {
    expect(toMetaDescription(null)).toBe('')
  })
})

describe('hasIndexableDescription', () => {
  it('rejects empty and short descriptions', () => {
    expect(hasIndexableDescription(undefined)).toBe(false)
    expect(hasIndexableDescription('A genre.')).toBe(false)
    expect(hasIndexableDescription('x'.repeat(MIN_INDEXABLE_DESCRIPTION_LENGTH - 1))).toBe(false)
  })

  it('accepts a substantial description', () => {
    expect(hasIndexableDescription('x'.repeat(MIN_INDEXABLE_DESCRIPTION_LENGTH))).toBe(true)
  })
})

describe('listNames', () => {
  it('joins names naturally and summarises the rest', () => {
    expect(listNames([])).toBe('')
    expect(listNames(['Ghana'])).toBe('Ghana')
    expect(listNames(['Ghana', 'Nigeria'])).toBe('Ghana and Nigeria')
    expect(listNames(['A', 'B', 'C', 'D', 'E'])).toBe('A, B, C and 2 more')
  })

  it('drops duplicates', () => {
    expect(listNames(['Ghana', 'Ghana'])).toBe('Ghana')
  })
})

describe('sameAsLinks', () => {
  it('keeps only Wikipedia and Wikidata links', () => {
    expect(sameAsLinks([
      'https://en.wikipedia.org/wiki/Highlife',
      'https://www.wikidata.org/wiki/Q1145916',
      'https://example.org/highlife',
      'http://en.wikipedia.org/wiki/Insecure'
    ])).toEqual([
      'https://en.wikipedia.org/wiki/Highlife',
      'https://www.wikidata.org/wiki/Q1145916'
    ])
  })
})
