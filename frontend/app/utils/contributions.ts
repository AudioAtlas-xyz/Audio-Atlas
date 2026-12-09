import type { MyContribution } from '~/types/saved'

export type ContributionFilter = 'all' | 'live' | 'review' | 'rejected'

/** Which filter chip a contribution belongs to. */
export function contributionGroup(c: Pick<MyContribution, 'status'>): Exclude<ContributionFilter, 'all'> {
  if (c.status === 'approved') return 'live'
  if (c.status === 'rejected') return 'rejected'
  return 'review'
}

/** What the contributor reads about where their submission stands. */
export function contributionStatus(c: Pick<MyContribution, 'status' | 'kind' | 'liveGenreName'>): { label: string, text: string } {
  switch (c.status) {
    case 'approved':
      return {
        label: 'Live',
        text: c.liveGenreName
          ? (c.kind === 'edit' ? 'Your changes are on the genre page.' : 'Now on the atlas, with you as its author.')
          : 'Approved. The genre has since been renamed or merged by a curator.'
      }
    case 'rejected':
      return { label: 'Not accepted', text: '' }
    case 'on-hold':
      return {
        label: 'Cultural review',
        text: 'It is getting an extra review under our cultural sensitivity guidelines before it can go live. Nothing is wrong with it.'
      }
    default:
      return { label: 'Waiting for review', text: 'A curator will look at it soon. The outcome will show here.' }
  }
}

/** "6 Dec" or "6 Dec 2025". */
export function shortDate(iso: string | null | undefined, now: Date = new Date()): string {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  return d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(d.getFullYear() === now.getFullYear() ? {} : { year: 'numeric' }) })
}
