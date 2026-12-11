// What a phone remembers between page loads. Nothing personal: a random device token and, briefly, a link
// parameter that arrived before the phone was ready to use it. Storage can be unavailable (private mode), so
// every access is guarded.

const TOKEN_KEY = 'wheehunts.deviceToken'
const CARD_KEY = 'wheehunts.pendingCard'
const JOIN_KEY = 'wheehunts.pendingJoin'
const START_KEY = 'wheehunts.pendingStart'

function read(storage: Storage | undefined, key: string): string | null {
  try {
    return storage?.getItem(key) ?? null
  } catch {
    return null
  }
}

function write(storage: Storage | undefined, key: string, value: string | null) {
  try {
    if (value === null) storage?.removeItem(key)
    else storage?.setItem(key, value)
  } catch {
    // storage unavailable: the phone simply has to join again after a reload
  }
}

export const readDeviceToken = () => read(globalThis.localStorage, TOKEN_KEY)
export const saveDeviceToken = (token: string | null) => write(globalThis.localStorage, TOKEN_KEY, token)

/**
 * Takes a parameter from the address and removes it, so a reload does not repeat it, and keeps it in session
 * storage until it has been used (the page may mount twice in development, and a card can arrive before joining).
 */
function takeFromUrl(param: string, key: string): string | null {
  const url = new URL(window.location.href)
  const fromUrl = url.searchParams.get(param)
  if (fromUrl) {
    write(globalThis.sessionStorage, key, fromUrl)
    url.searchParams.delete(param)
    window.history.replaceState(null, '', url.pathname + url.search + url.hash)
  }
  return read(globalThis.sessionStorage, key)
}

/** A printed scene card links to `<player>/?c=<token>`. */
export const takePendingCardFromUrl = () => takeFromUrl('c', CARD_KEY)
export const clearPendingCard = () => write(globalThis.sessionStorage, CARD_KEY, null)

/** The join QR shown to the kids links to `<player>/?j=<join code>`. */
export const takeJoinCodeFromUrl = () => takeFromUrl('j', JOIN_KEY)
export const clearPendingJoin = () => write(globalThis.sessionStorage, JOIN_KEY, null)

/** The hunt's "new session" QR links to `<player>/?s=<start token>`. */
export const takeStartTokenFromUrl = () => takeFromUrl('s', START_KEY)
export const clearPendingStart = () => write(globalThis.sessionStorage, START_KEY, null)
