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
  /** For a container (`box`, `columns`): the blocks inside it, by area. Other types never have any. */
  children?: Record<string, Block[]>
}

/**
 * One way to say "show this picture" (src/WheeHunts.Domain/Puzzles/MediaReference.cs). Used by every block that has an
 * image. A Blueprint may only use public uploads; a slot is filled with a private photo by each Hunt.
 */
export type MediaSource = { kind: 'asset'; mediaId: string } | { kind: 'url'; url: string }
export type MediaReference =
  | MediaSource
  | { kind: 'slot'; slot: string }
  /** One cell of a sprite sheet, numbered from the top left, row by row. */
  | { kind: 'sprite'; sheet: MediaSource; columns: number; rows: number; index: number }

export interface UploadedImage {
  id: string
  width: number
  height: number
  thumb: string
  display: string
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

/** A condition in the rules language (`{ "type": "state", ... }`). The server checks it; the editor passes it on. */
export type Condition = Record<string, unknown>

export interface Connection {
  id: string
  fromSceneId: string
  toSceneId: string
  /** A scene with an enforced connection pointing at it can only be entered from a scene that leads to it. */
  enforced: boolean
  /** Only on an enforced connection: the way through stays locked until this holds. */
  unlockWhen?: Condition | null
}

/** What the validator found. `code` is stable; `subject` is the id of the scene, connection, item or slot it is about. */
export interface ValidationIssue {
  severity: 'error' | 'warning'
  code: string
  subject?: string | null
  parameters?: Record<string, string> | null
}

export interface BlueprintSummary {
  id: string
  title: string
  description: string | null
  language: string | null
  sceneCount: number
  updatedAt: string
}

/** A role a player can take. `attributes` are for rules; the editor keeps them as they are. */
export interface CharacterDefinition {
  id: string
  name: string
  attributes?: Record<string, unknown>
  /** The id of the scene this role is in when the game starts. Such a role cannot be picked at the start. */
  startScene?: string
}

/** A kind of thing players carry or find. Rules refer to it by `id`; players see the name, description and icon. */
/** Where some of an item lies when a game starts: on a scene's floor or with a role. Exactly one of `scene` and `character`. */
export interface ItemPlacement {
  scene?: string
  character?: string
  count: number
}

export interface ItemDefinition {
  id: string
  name: string
  description?: string
  /** Where it starts. Empty when the item only turns up through rules. */
  start?: ItemPlacement[]
  /** A public image, an address, a cell of a sprite sheet, or a slot the Hunt fills with a photo of the real object. */
  icon?: MediaReference
}

/** One rule: when something happens (`on`), and the conditions hold (`when`), do the `effects`. In the rules language. */
export interface Interaction {
  id: string
  on: Record<string, unknown>
  when?: Condition
  effects: Record<string, unknown>[]
  otherwise?: Record<string, unknown>[]
}

/** The rules of a plan. Parts the editor does not know are kept as they are. */
export interface RuleSet {
  interactions?: Interaction[]
  stateDefaults?: unknown[]
  [other: string]: unknown
}

export interface Blueprint {
  id: string
  title: string
  description: string | null
  language: string | null
  startSceneId: string | null
  scenes: Scene[]
  connections: Connection[]
  characters: CharacterDefinition[]
  items: ItemDefinition[]
  rules: RuleSet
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

/** A picture slot of the plan and this hunt's photo of it (a private image of the parent), or null when it has none. */
export interface HuntSlot {
  slot: string
  mediaId: string | null
}

export interface Hunt {
  id: string
  blueprintId: string
  name: string
  entryPoints: EntryPoint[]
  slots: HuntSlot[]
  /** What is still missing before the hunt can be played (the validator). */
  issues: ValidationIssue[]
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
  /** Replaces the roles players can take. */
  setCharacters(id: string, characters: CharacterDefinition[]): Promise<Blueprint>
  /** Replaces the item definitions. */
  setItems(id: string, items: ItemDefinition[]): Promise<Blueprint>
  /** Replaces the rules. An invalid rule comes back as an error whose path points at it (`$.interactions[0].on.type`). */
  setRules(id: string, rules: RuleSet): Promise<Blueprint>

  connect(blueprintId: string, fromSceneId: string, toSceneId: string, enforced: boolean): Promise<Connection>
  disconnect(blueprintId: string, connectionId: string): Promise<void>
  /** Sets both settings of a connection at once. Without a condition, any condition it had is removed. */
  updateConnection(blueprintId: string, connectionId: string, settings: { enforced: boolean; unlockWhen: Condition | null }): Promise<Connection>
  /** What the validator finds in the plan: scenes nobody can reach, locks that cannot open, unknown items. */
  validateBlueprint(blueprintId: string): Promise<ValidationIssue[]>

  addScene(blueprintId: string, input: SceneInput): Promise<Scene>
  updateScene(blueprintId: string, sceneId: string, input: SceneInput): Promise<Scene>
  removeScene(blueprintId: string, sceneId: string): Promise<void>
  setBlocks(blueprintId: string, sceneId: string, blocks: Block[]): Promise<Scene>
  setSetupBlocks(blueprintId: string, sceneId: string, blocks: SetupBlock[]): Promise<Scene>

  /** Uploads an image to Media. A Blueprint can only use public images. */
  uploadImage(file: File, visibility: 'public' | 'private'): Promise<UploadedImage>
  /** Where the author's browser can show an uploaded image (the author's cookie opens even private ones). */
  mediaUrl(mediaId: string, variant: 'thumb' | 'display'): string

  listHunts(): Promise<HuntSummary[]>
  createHunt(blueprintId: string, name: string | null): Promise<Hunt>
  getHunt(id: string): Promise<Hunt>
  deleteHunt(id: string): Promise<void>
  syncEntryPoints(id: string): Promise<Hunt>
  /** Sets the hunt's photo of a slot. The image must be a private upload of the signed-in parent. */
  setHuntSlotPhoto(huntId: string, slot: string, mediaId: string): Promise<Hunt>
  clearHuntSlotPhoto(huntId: string, slot: string): Promise<Hunt>
  listSessions(huntId: string): Promise<Session[]>
  startSession(huntId: string): Promise<Session>
  endSession(sessionId: string): Promise<void>
}
