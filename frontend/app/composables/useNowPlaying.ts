import { computed } from 'vue'

export interface PlayableGenre {
  id: string
  name: string
  exampleSongYoutubeId?: string | null
}

/**
 * One player for the whole site. Music started from the globe keeps playing
 * while the visitor opens a genre page, browses or picks another country:
 * the state lives here and the player itself (PlayerBar) sits in the layout,
 * which stays mounted across route changes.
 */
export const useNowPlaying = () => {
  const queue = useState<PlayableGenre[]>('now-playing-queue', () => [])
  const currentId = useState<string | null>('now-playing-id', () => null)
  const source = useState<string | null>('now-playing-source', () => null)
  // Set by the country panel while it is open, so the player can move out of
  // its way on phones.
  const panelOpen = useState<boolean>('country-panel-open', () => false)

  const current = computed(() => queue.value.find(g => g.id === currentId.value) ?? null)

  // A playlist order, not anything security-sensitive: Math.random is fine.
  const shuffle = <T>(items: T[]) => items
    .map(item => ({ item, key: Math.random() }))
    .sort((a, b) => a.key - b.key)
    .map(x => x.item)

  /**
   * Plays `genreId` from `genres`, or a random one of them. The rest are
   * queued in random order for "next".
   */
  const play = (genres: PlayableGenre[], genreId: string | null, from: string | null) => {
    const playable = genres.filter(g => g.exampleSongYoutubeId)
    if (!playable.length) return
    const first = playable.find(g => g.id === genreId) ?? shuffle(playable)[0]
    if (!first) return
    queue.value = [first, ...shuffle(playable.filter(g => g.id !== first.id))]
    currentId.value = first.id
    source.value = from
  }

  const next = () => {
    const list = queue.value
    if (list.length < 2) return
    const i = list.findIndex(g => g.id === currentId.value)
    const following = list[(i + 1) % list.length]
    if (following) currentId.value = following.id
  }

  const stop = () => {
    currentId.value = null
    queue.value = []
    source.value = null
  }

  return { queue, currentId, current, source, panelOpen, play, next, stop }
}
