import { describe, expect, it } from 'vitest'
import { buildGenreSlugIndex, countryPath, genrePath, genreSlug } from '~/utils/genreSlug'

describe('genreSlug', () => {
  it('lowercases and hyphenates', () => {
    expect(genreSlug('Bubblegum (South African Pop)')).toBe('bubblegum-south-african-pop')
    expect(genreSlug('Hip-Hop')).toBe('hip-hop')
    expect(genreSlug('  Drum & Bass ')).toBe('drum-and-bass')
  })

  it('folds accented letters to ASCII', () => {
    expect(genreSlug('Merengue Caraqueño')).toBe('merengue-caraqueno')
    expect(genreSlug('Sutartinės')).toBe('sutartines')
    expect(genreSlug('Sāsā')).toBe('sasa')
    expect(genreSlug('Coupé-Décalé')).toBe('coupe-decale')
  })

  it('handles letters normalisation leaves alone', () => {
    expect(genreSlug('Għana')).toBe('ghana')
    expect(genreSlug('Smørgåsbord')).toBe('smorgasbord')
  })

  it('keeps words joined across apostrophes and okinas', () => {
    expect(genreSlug('\'Ōte\'a')).toBe('otea')
    expect(genreSlug('Mele Hula ʻŌlapa')).toBe('mele-hula-olapa')
  })

  it('builds a page path', () => {
    expect(genrePath({ name: 'Electrotango' })).toBe('/genre/electrotango')
    expect(countryPath({ name: 'Côte d\'Ivoire' })).toBe('/country/cote-divoire')
    expect(countryPath({ name: 'Trinidad and Tobago' })).toBe('/country/trinidad-and-tobago')
  })
})

describe('buildGenreSlugIndex', () => {
  it('maps each slug to its genre id', () => {
    const { entries, collisions } = buildGenreSlugIndex([
      { id: 'a', name: 'Soca' },
      { id: 'b', name: 'Zouk' }
    ])
    expect(entries).toEqual([{ id: 'a', slug: 'soca' }, { id: 'b', slug: 'zouk' }])
    expect(collisions).toEqual([])
  })

  it('keeps the first genre on a shared slug and reports the collision', () => {
    const { entries, collisions } = buildGenreSlugIndex([
      { id: 'a', name: 'Hip Hop' },
      { id: 'b', name: 'Hip-Hop' }
    ])
    expect(entries).toEqual([{ id: 'a', slug: 'hip-hop' }])
    expect(collisions).toEqual([{ slug: 'hip-hop', names: ['Hip Hop', 'Hip-Hop'] }])
  })

  it('skips names with no usable characters', () => {
    expect(buildGenreSlugIndex([{ id: 'a', name: '???' }]).entries).toEqual([])
  })
})
