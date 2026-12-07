export interface NestedGenre {
  id: string
  name: string
  description?: string
  region?: string
  status?: string
  contributorsCount?: number
  aliases?: string[]
  /** Bare 11-character YouTube video ID, validated server-side. */
  exampleSongYoutubeId?: string | null
}
