import { ApiError } from './ApiError'
import type { Api, Blueprint, Connection, CurrentUser, Hunt, Scene, Session, UploadedImage, ValidationIssue } from './types'

export interface HttpApiOptions {
  /** Sent as Accept-Language so server messages come back in the UI language. */
  getLanguage: () => string
  /** Called when a request other than sign-in answers 401, so the app can show the sign-in page. */
  onUnauthorized: () => void
  baseUrl?: string
}

export function createHttpApi({ getLanguage, onUnauthorized, baseUrl = '' }: HttpApiOptions): Api {
  async function request<T>(method: string, path: string, body?: unknown, allow401 = false): Promise<T> {
    const response = await fetch(`${baseUrl}${path}`, {
      method,
      credentials: 'same-origin',
      headers: {
        'Accept-Language': getLanguage(),
        // A FormData body gets its multipart Content-Type (with the boundary) from the browser.
        ...(body !== undefined && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
      },
      body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body),
    })

    if (response.ok) {
      return (response.status === 204 ? undefined : await response.json()) as T
    }

    if (response.status === 401 && !allow401) {
      onUnauthorized()
    }

    let problem: { detail?: string; code?: string; parameters?: Record<string, unknown> } = {}
    try {
      problem = await response.json()
    } catch {
      // not a problem document (a proxy error, for example)
    }
    throw new ApiError(response.status, problem.code ?? null, problem.detail ?? response.statusText, problem.parameters)
  }

  const bp = (id: string) => `/api/blueprints/${id}`

  return {
    async me() {
      try {
        return await request<CurrentUser>('GET', '/api/auth/me', undefined, true)
      } catch (e) {
        if (e instanceof ApiError && e.status === 401) return null
        throw e
      }
    },
    login: (email, password) => request('POST', '/api/auth/login', { email, password }, true),
    register: (email, displayName, password) => request('POST', '/api/auth/register', { email, displayName, password }, true),
    logout: () => request('POST', '/api/auth/logout'),

    listBlueprints: () => request('GET', '/api/blueprints'),
    createBlueprint: (input) => request<Blueprint>('POST', '/api/blueprints', input),
    getBlueprint: (id) => request<Blueprint>('GET', bp(id)),
    updateBlueprint: (id, input) => request<Blueprint>('PUT', bp(id), input),
    deleteBlueprint: (id) => request('DELETE', bp(id)),
    setStartScene: (id, sceneId) => request<Blueprint>('PUT', `${bp(id)}/start-scene`, { sceneId }),
    setCharacters: (id, characters) => request<Blueprint>('PUT', `${bp(id)}/characters`, characters),
    setItems: (id, items) => request<Blueprint>('PUT', `${bp(id)}/items`, items),
    setRules: (id, rules) => request<Blueprint>('PUT', `${bp(id)}/rules`, rules),

    connect: (id, fromSceneId, toSceneId, enforced) => request<Connection>('POST', `${bp(id)}/connections`, { fromSceneId, toSceneId, enforced }),
    disconnect: (id, connectionId) => request('DELETE', `${bp(id)}/connections/${connectionId}`),
    updateConnection: (id, connectionId, settings) => request<Connection>('PUT', `${bp(id)}/connections/${connectionId}`, settings),
    validateBlueprint: async (id) => (await request<{ issues: ValidationIssue[] }>('GET', `${bp(id)}/validation`)).issues,

    addScene: (id, input) => request<Scene>('POST', `${bp(id)}/scenes`, input),
    updateScene: (id, sceneId, input) => request<Scene>('PUT', `${bp(id)}/scenes/${sceneId}`, input),
    removeScene: (id, sceneId) => request('DELETE', `${bp(id)}/scenes/${sceneId}`),
    setBlocks: (id, sceneId, blocks) => request<Scene>('PUT', `${bp(id)}/scenes/${sceneId}/blocks`, blocks),
    setSetupBlocks: (id, sceneId, blocks) => request<Scene>('PUT', `${bp(id)}/scenes/${sceneId}/setup-blocks`, blocks),

    uploadImage: (file, visibility) => {
      const form = new FormData()
      form.append('file', file)
      form.append('visibility', visibility)
      return request<UploadedImage>('POST', '/api/media', form)
    },
    mediaUrl: (mediaId, variant) => `${baseUrl}/api/media/${mediaId}/${variant}`,

    listHunts: () => request('GET', '/api/hunts'),
    createHunt: (blueprintId, name) => request<Hunt>('POST', '/api/hunts', { blueprintId, name }),
    getHunt: (id) => request<Hunt>('GET', `/api/hunts/${id}`),
    deleteHunt: (id) => request('DELETE', `/api/hunts/${id}`),
    syncEntryPoints: (id) => request<Hunt>('POST', `/api/hunts/${id}/entry-points`),
    setHuntSlotPhoto: (id, slot, mediaId) => request<Hunt>('PUT', `/api/hunts/${id}/slots/${encodeURIComponent(slot)}`, { mediaId }),
    clearHuntSlotPhoto: (id, slot) => request<Hunt>('DELETE', `/api/hunts/${id}/slots/${encodeURIComponent(slot)}`),
    listSessions: (huntId) => request<Session[]>('GET', `/api/hunts/${huntId}/sessions`),
    startSession: (huntId) => request<Session>('POST', `/api/hunts/${huntId}/sessions`),
    endSession: (sessionId) => request('POST', `/api/sessions/${sessionId}/end`),
  }
}
