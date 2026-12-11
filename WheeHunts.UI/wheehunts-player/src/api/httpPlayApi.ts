import { ApiError } from './ApiError'
import type { ActionResponse, JoinResponse, PlayApi, PlayerView } from './types'

export interface HttpPlayApiOptions {
  getLanguage: () => string
  /** The device token this phone got when it joined, or null. Read on every call. */
  getDeviceToken: () => string | null
  /** Called when the server no longer knows this phone (401), so the app can go back to the join screen. */
  onUnauthorized: () => void
  baseUrl?: string
}

export function createHttpPlayApi({ getLanguage, getDeviceToken, onUnauthorized, baseUrl = '' }: HttpPlayApiOptions): PlayApi {
  async function send(method: string, path: string, body?: unknown, extra: Record<string, string> = {}): Promise<Response> {
    const token = getDeviceToken()
    const response = await fetch(`${baseUrl}${path}`, {
      method,
      headers: {
        'Accept-Language': getLanguage(),
        ...(token ? { Authorization: `Device ${token}` } : {}),
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...extra,
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    })

    if (response.ok || response.status === 304) return response

    // Joining is anonymous, so a 401 there cannot mean "your phone was forgotten".
    if (response.status === 401 && token) onUnauthorized()

    let problem: { detail?: string; code?: string } = {}
    try {
      problem = await response.json()
    } catch {
      // not a problem document (a proxy error, for example)
    }
    throw new ApiError(response.status, problem.code ?? null, problem.detail ?? response.statusText)
  }

  const act = async (method: string, path: string, body?: unknown): Promise<ActionResponse> => {
    const response = await send(method, path, body)
    return (await response.json()) as ActionResponse
  }

  return {
    async join(joinCode) {
      const response = await send('POST', '/api/play/join', { joinCode })
      return (await response.json()) as JoinResponse
    },

    async start(token) {
      const response = await send('POST', '/api/play/start', { token })
      return (await response.json()) as JoinResponse
    },

    async startMatches(token) {
      const response = await send('POST', '/api/play/start/match', { token })
      return ((await response.json()) as { sameHunt: boolean }).sameHunt
    },

    async poll(etag) {
      const response = await send('GET', '/api/play/session', undefined, etag ? { 'If-None-Match': etag } : {})
      if (response.status === 304) return { changed: false }
      return { changed: true, view: (await response.json()) as PlayerView, etag: response.headers.get('ETag') }
    },

    openScene: (token) => act('POST', '/api/play/open', { token }),
    attempt: (blockId, input) => act('POST', `/api/play/puzzles/${encodeURIComponent(blockId)}/attempt`, { input }),
    chooseCharacter: (characterId) => act('PUT', '/api/play/character', { characterId }),
    take: (item, count = 1) => act('POST', '/api/play/items/take', { item, count }),
    drop: (item, count = 1) => act('POST', '/api/play/items/drop', { item, count }),
  }
}
