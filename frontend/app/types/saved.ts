/** One genre as /api/saved-genres returns it. */
export interface SavedGenre {
  id: string
  name: string
  description?: string | null
  startYear?: number | null
  exampleSongYoutubeId?: string | null
  countries: Array<{ name: string, isoCode: string }>
  /** When the user saved it; null from the public lookups. */
  savedAt?: string | null
  /** When the genre joined the atlas; null for genres older than that record. */
  createdAt?: string | null
}

export interface MergeSavedResult {
  added: number
  alreadySaved: number
  skipped: number
  total: number
}

/** One of your own submissions, from /api/user/contributions. */
export interface MyContribution {
  id: string
  kind: 'new' | 'edit'
  name: string
  status: 'pending' | 'approved' | 'rejected' | 'on-hold'
  submittedAt: string
  reviewedAt?: string | null
  rejectionReason?: string | null
  guidelineRef?: string | null
  curatorNote?: string | null
  /** Name of the live genre it created or changed; null when there is no page to link to. */
  liveGenreName?: string | null
  countries: string[]
}
