// Where the player app lives, so the editor can build the link inside the join QR. Phones cannot reach
// "localhost", so the author edits this to the computer's address on the home network (or the real address
// once hosted). It is remembered in the browser. Not a secret and not personal.

const KEY = 'wheehunts.playerUrl'

/** In development the player's Vite server runs on 5174 (see wheehunts-player/vite.config.ts). */
const guess = () => import.meta.env.VITE_PLAYER_URL ?? `${window.location.protocol}//${window.location.hostname}:5174`

export function readPlayerUrl(): string {
  try {
    return localStorage.getItem(KEY) ?? guess()
  } catch {
    return guess()
  }
}

export function savePlayerUrl(url: string) {
  try {
    localStorage.setItem(KEY, url)
  } catch {
    // storage unavailable: the field simply resets on reload
  }
}

/** The address a phone opens to start a new game of a hunt: `<player>/?s=<start token>`. Null while the player address is not a valid URL. */
export function startLink(playerUrl: string, startToken: string): string | null {
  try {
    const url = new URL(playerUrl.trim())
    url.searchParams.set('s', startToken)
    return url.toString()
  } catch {
    return null
  }
}

/** The address a phone opens to join a game: `<player>/?j=<code>`. Null while the player address is not a valid URL. */
export function joinLink(playerUrl: string, joinCode: string): string | null {
  try {
    const url = new URL(playerUrl.trim())
    url.searchParams.set('j', joinCode)
    return url.toString()
  } catch {
    return null
  }
}
