import { ApiError } from './ApiError'
import type { AddedBlueprint, Api, Blueprint, LiftResult, MergeResult, Connection, CurrentUser, Hunt, Plan, PlanRef, Scene, Session, UploadedImage, ValidationIssue } from './types'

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

  // A hunt and a blueprint share every content endpoint under their own prefix.
  const at = (plan: PlanRef) => `/api/${plan.kind === 'hunt' ? 'hunts' : 'blueprints'}/${plan.id}`
  const hunt = (id: string): PlanRef => ({ kind: 'hunt', id })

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

    listBlueprints: (filter) => {
      const query = new URLSearchParams()
      if (filter?.scope) query.set('scope', filter.scope)
      if (filter?.language) query.set('language', filter.language)
      const text = query.toString()
      return request('GET', `/api/blueprints${text ? `?${text}` : ''}`)
    },
    listMaterials: () => request('GET', '/api/catalogue/materials'),
    createBlueprint: (input) => request<Blueprint>('POST', '/api/blueprints', input),
    setVisibility: (blueprintId, isPublic) => request<Blueprint>('PUT', `/api/blueprints/${blueprintId}/visibility`, { isPublic }),
    setDetails: (blueprintId, details) => request<Blueprint>('PUT', `/api/blueprints/${blueprintId}/details`, details),
    listHunts: () => request('GET', '/api/hunts'),
    createHunt: (input) => request<Hunt>('POST', '/api/hunts', input),
    getHunt: (id) => request<Hunt>('GET', at(hunt(id))),
    getBlueprint: (id) => request<Blueprint>('GET', at({ kind: 'blueprint', id })),

    updatePlan: (plan, input) => request<Plan>('PUT', at(plan), input),
    deletePlan: (plan) => request('DELETE', at(plan)),
    setStartScene: (plan, sceneId) => request<Plan>('PUT', `${at(plan)}/start-scene`, { sceneId }),
    setCharacters: (plan, characters) => request<Plan>('PUT', `${at(plan)}/characters`, characters),
    setItems: (plan, items) => request<Plan>('PUT', `${at(plan)}/items`, items),
    setRules: (plan, rules) => request<Plan>('PUT', `${at(plan)}/rules`, rules),

    connect: (plan, fromSceneId, toSceneId, enforced) => request<Connection>('POST', `${at(plan)}/connections`, { fromSceneId, toSceneId, enforced }),
    disconnect: (plan, connectionId) => request('DELETE', `${at(plan)}/connections/${connectionId}`),
    updateConnection: (plan, connectionId, settings) => request<Connection>('PUT', `${at(plan)}/connections/${connectionId}`, settings),
    validatePlan: async (plan) => (await request<{ issues: ValidationIssue[] }>('GET', `${at(plan)}/validation`)).issues,

    addScene: (plan, input) => request<Scene>('POST', `${at(plan)}/scenes`, input),
    updateScene: (plan, sceneId, input) => request<Scene>('PUT', `${at(plan)}/scenes/${sceneId}`, input),
    removeScene: (plan, sceneId) => request('DELETE', `${at(plan)}/scenes/${sceneId}`),
    setBlocks: (plan, sceneId, blocks) => request<Scene>('PUT', `${at(plan)}/scenes/${sceneId}/blocks`, blocks),
    setSetupBlocks: (plan, sceneId, blocks) => request<Scene>('PUT', `${at(plan)}/scenes/${sceneId}/setup-blocks`, blocks),

    liftScenes: (huntId, input) => request<LiftResult>('POST', `${at(hunt(huntId))}/lift`, input),
    addBlueprint: (huntId, blueprintId) => request<AddedBlueprint>('POST', `${at(hunt(huntId))}/blueprints`, { blueprintId }),
    mergeScene: (plan, sceneId, source) => request<MergeResult>('POST', `${at(plan)}/scenes/${sceneId}/merge`, source),

    uploadImage: (file, visibility) => {
      const form = new FormData()
      form.append('file', file)
      form.append('visibility', visibility)
      return request<UploadedImage>('POST', '/api/media', form)
    },
    mediaUrl: (mediaId, variant) => `${baseUrl}/api/media/${mediaId}/${variant}`,

    syncEntryPoints: (id) => request<Hunt>('POST', `/api/hunts/${id}/entry-points`),
    regenerateStartToken: (id) => request<Hunt>('POST', `/api/hunts/${id}/start-token/regenerate`),
    setMaxActiveSessions: (id, maxActiveSessions) => request<Hunt>('PUT', `/api/hunts/${id}/settings`, { maxActiveSessions }),
    listSessions: (huntId) => request<Session[]>('GET', `/api/hunts/${huntId}/sessions`),
    startSession: (huntId) => request<Session>('POST', `/api/hunts/${huntId}/sessions`),
    endSession: (sessionId) => request('POST', `/api/sessions/${sessionId}/end`),
  }
}
