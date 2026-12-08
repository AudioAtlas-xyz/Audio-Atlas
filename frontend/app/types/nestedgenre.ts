export interface NestedGenre {
  id: string
  name: string
  description?: string
  region?: string
  status?: string
  contributorsCount?: number
  aliases?: string[]
  /** Year the genre emerged, when known. */
  startYear?: number | null
  /** Bare 11-character YouTube video ID, validated server-side. */
  exampleSongYoutubeId?: string | null
}
