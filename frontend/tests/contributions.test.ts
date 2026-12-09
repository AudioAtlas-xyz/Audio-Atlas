import { describe, expect, it } from 'vitest'
import { contributionGroup, contributionStatus, shortDate } from '~/utils/contributions'

describe('contribution statuses', () => {
  it('groups every state into a filter', () => {
    expect(contributionGroup({ status: 'approved' })).toBe('live')
    expect(contributionGroup({ status: 'rejected' })).toBe('rejected')
    expect(contributionGroup({ status: 'pending' })).toBe('review')
    expect(contributionGroup({ status: 'on-hold' })).toBe('review')
  })

  it('words cultural review so it does not read as a problem', () => {
    const s = contributionStatus({ status: 'on-hold', kind: 'new', liveGenreName: null })
    expect(s.label).toBe('Cultural review')
    expect(s.text).toContain('Nothing is wrong with it')
  })

  it('says why an approved genre has no link', () => {
    expect(contributionStatus({ status: 'approved', kind: 'new', liveGenreName: 'Burger Highlife' }).text).toContain('Now on the atlas')
    expect(contributionStatus({ status: 'approved', kind: 'edit', liveGenreName: 'Highlife' }).text).toContain('genre page')
    expect(contributionStatus({ status: 'approved', kind: 'new', liveGenreName: null }).text).toContain('renamed or merged')
  })

  it('formats dates briefly', () => {
    const now = new Date(2026, 11, 9)
    expect(shortDate(new Date(2026, 11, 6).toISOString(), now)).toBe('6 Dec')
    expect(shortDate(new Date(2025, 9, 2).toISOString(), now)).toBe('2 Oct 2025')
    expect(shortDate(null, now)).toBe('')
  })
})
