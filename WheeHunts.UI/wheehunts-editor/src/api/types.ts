// Hand-written to match src/WheeHunts.Api/Contracts and the Access endpoints.
// (Generating these from /openapi/v1.json is a later step; keep this file small and in step with the API.)

export type SceneMedium = 'Virtual' | 'Physical' | 'Hybrid'

export interface CurrentUser {
  userId: string
  email: string
  displayName: string
  isPlatformAdmin: boolean
}

/** A block in a scene's player layout. `config` depends on `type`; unknown types are preserved untouched. */
export interface Block {
  id: string
  type: string
  config: Record<string, unknown>
  visibleWhen?: unknown
}

export interface TextBlockConfig {
  text: string
  style?: 'body' | 'heading' | 'hint'
}

export type SetupSection = 'setup' | 'runbook' | 'reset'

/** Content for the parent only, never shown to players: a step of the setup manual, run book or reset list. */
export interface SetupBlock {
  id: string
  section: SetupSection
  type: string
  config: Record<string, unknown>
}

export interface Scene {
  id: string
  title: string
  description: string | null
  medium: SceneMedium
  place: string | null
  blocks: Block[]
  setupBlocks: SetupBlock[]
}

export interface SceneInput {
  title: string
  description: string | null
  medium: SceneMedium
  place: string | null
}

export interface Connection {
  id: string
  fromSceneId: string
  toSceneId: string
  enforced: boolean
}

export interface BlueprintSummary {
  id: string
  title: string
  description: string | null
  language: string | null
  sceneCount: number
  updatedAt: string
}

export interface Blueprint {
  id: string
  title: string
  description: string | null
  language: string | null
  startSceneId: string | null
  scenes: Scene[]
  connections: Connection[]
  createdAt: string
  updatedAt: string
}

export interface BlueprintInput {
  title: string
  description: string | null
  language: string | null
}

export interface EntryPoint {
  id: string
  sceneId: string
  sceneTitle: string
  /** Goes into the QR code. */
  token: string
  /** Short code to type when the QR will not scan, as stored (8 characters, no dash). */
  code: string
}

export interface HuntSummary {
  id: string
  blueprintId: string
  name: string
  entryPointCount: number
  updatedAt: string
}

export interface Hunt {
  id: string
  blueprintId: string
  name: string
  entryPoints: EntryPoint[]
  createdAt: string
  updatedAt: string
}

export interface Session {
  id: string
  huntId: string
  joinCode: string
  status: string
  deviceCount: number
  createdAt: string
  endedAt: string | null
}

/** Everything the editor needs from the server. Stories use an in-memory implementation. */
export interface Api {
  me(): Promise<CurrentUser | null>
  login(email: string, password: string): Promise<void>
  register(email: string, displayName: string, password: string): Promise<void>
  logout(): Promise<void>

  listBlueprints(): Promise<BlueprintSummary[]>
  createBlueprint(input: BlueprintInput): Promise<Blueprint>
  getBlueprint(id: string): Promise<Blueprint>
  updateBlueprint(id: string, input: BlueprintInput): Promise<Blueprint>
  deleteBlueprint(id: string): Promise<void>
  setStartScene(id: string, sceneId: string): Promise<Blueprint>

  addScene(blueprintId: string, input: SceneInput): Promise<Scene>
  updateScene(blueprintId: string, sceneId: string, input: SceneInput): Promise<Scene>
  removeScene(blueprintId: string, sceneId: string): Promise<void>
  setBlocks(blueprintId: string, sceneId: string, blocks: Block[]): Promise<Scene>

  listHunts(): Promise<HuntSummary[]>
  createHunt(blueprintId: string, name: string | null): Promise<Hunt>
  getHunt(id: string): Promise<Hunt>
  deleteHunt(id: string): Promise<void>
  syncEntryPoints(id: string): Promise<Hunt>
  listSessions(huntId: string): Promise<Session[]>
  startSession(huntId: string): Promise<Session>
  endSession(sessionId: string): Promise<void>
}
