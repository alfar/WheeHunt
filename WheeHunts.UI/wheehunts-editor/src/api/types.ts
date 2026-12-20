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
 * image. A Blueprint may only use public uploads; a Hunt may also use the author's own private photos. `none` is an
 * empty image, "still to do": a hunt lists it on its to-do list and cannot be started from the QR code until it is filled.
 */
export type MediaSource = { kind: 'asset'; mediaId: string } | { kind: 'url'; url: string }
export type MediaReference =
  | MediaSource
  | { kind: 'none' }
  /** One cell of a sprite sheet, numbered from the top left, row by row. */
  | { kind: 'sprite'; sheet: MediaSource; columns: number; rows: number; index: number }

export interface UploadedImage {
  id: string
  width: number
  height: number
  thumb: string
  display: string
}

export type SetupSection = 'setup' | 'runbook' | 'reset' | 'handout'

/**
 * Content for the parent only, never shown to players on a phone: a step of the setup manual, run book or reset list, or
 * (`handout`) a sheet to print and hand to the children.
 */
export interface SetupBlock {
  id: string
  section: SetupSection
  type: string
  config: Record<string, unknown>
  /** For a `handout`, `columns` or `box` block (handouts only): the blocks inside it, by area (`default`; `left` and `right`). They share its section. */
  children?: Record<string, SetupBlock[]>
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

/** What the validator found. `code` is stable; `subject` is the id of the scene, connection, item or block it is about. */
export interface ValidationIssue {
  severity: 'error' | 'warning'
  code: string
  subject?: string | null
  parameters?: Record<string, string> | null
}

/** A material or tool a blueprint needs, by its catalogue id. `kind` comes from the catalogue. */
export interface MaterialRequirement {
  id: string
  kind: 'material' | 'tool'
  quantity: number
  optional: boolean
}

/** What a blueprint says about itself for someone choosing one: who it suits, what it takes and what it needs. All optional. */
export interface BlueprintDetails {
  ageMin: number | null
  ageMax: number | null
  prepMinutes: number | null
  reusable: boolean
  yields: string | null
  materials: MaterialRequirement[]
}

/** What the author says in the details form (the kind of each material is looked up from the catalogue by the server). */
export interface DetailsInput {
  ageMin: number | null
  ageMax: number | null
  prepMinutes: number | null
  reusable: boolean
  yields: string | null
  materials: { id: string; quantity: number; optional: boolean }[]
}

/** A material or tool from the catalogue, named in the request language. */
export interface Material {
  id: string
  kind: 'material' | 'tool'
  name: string
}

export interface BlueprintSummary {
  id: string
  title: string
  description: string | null
  language: string | null
  sceneCount: number
  updatedAt: string
  /** Every author can read, add and merge it. Only its owner can change it. */
  isPublic?: boolean
  /** False for someone else's public blueprint: it can be added and merged, not edited. */
  mine?: boolean
  /** Set when the owner said something about it (age, preparation, materials). */
  details?: BlueprintDetails | null
}

/** Which blueprints to list: the author's own, the public ones (also the author's), or both; optionally only one language. */
export interface BlueprintFilter {
  scope?: 'mine' | 'public'
  language?: string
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
  /** A public image (in a hunt also the author's own photo), an address, or a cell of a sprite sheet. */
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

/** What a hunt and a blueprint have in common: the content the author edits. */
interface PlanBase {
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

export type PlanKind = 'hunt' | 'blueprint'

/** Names a hunt or a blueprint: the content endpoints are the same for both, at different addresses. A plan is one. */
export interface PlanRef {
  kind: PlanKind
  id: string
}

/** A reusable fragment: some scenes with what they need. It holds no private photos and is never checked for completeness. */
export interface Blueprint extends PlanBase {
  kind: 'blueprint'
  /** Optional hints: the scene a hunt leads into, and the scene that leads on. */
  entrySceneId: string | null
  exitSceneId: string | null
  isPublic?: boolean
  mine?: boolean
  details?: BlueprintDetails | null
}

/** What the author edits and plays: a plan plus the cards to print, the "new session" code and the game limit. */
export interface Hunt extends PlanBase {
  kind: 'hunt'
  entryPoints: EntryPoint[]
  /** The secret in the "new session" QR code. */
  startToken: string
  /** How many games may run at once when they are started from that QR code. */
  maxActiveSessions: number
}

export type Plan = Hunt | Blueprint

export interface PlanInput {
  title: string
  description: string | null
  language: string | null
}

/** A new hunt: blank, or a copy of a blueprint the author may read. */
export interface HuntInput extends PlanInput {
  blueprintId?: string
}

/** A new blueprint: empty, or a copy of a blueprint the author may read. */
export type NewBlueprintInput = HuntInput

/** Something a lift could not take along: a `rule` or `condition` that reaches outside the chosen scenes (`outside`) or belongs to none (`unattached`). */
export interface LeftOut {
  kind: string
  id: string
  reason: string
}

export interface LiftResult {
  blueprint: Blueprint
  leftOut: LeftOut[]
}

/** A scene was merged into another: the plan as it is now, and what could not come along. */
export interface MergeResult {
  plan: Plan
  leftOut: LeftOut[]
}

/** A blueprint was copied into a hunt. `scenes` maps each blueprint scene to its copy; entry and exit are the copies to connect up. */
export interface AddedBlueprint {
  hunt: Hunt
  scenes: Record<string, string>
  entrySceneId: string | null
  exitSceneId: string | null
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
  title: string
  sceneCount: number
  entryPointCount: number
  activeSessionCount: number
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

  /** The author's own blueprints and the public ones, optionally only the public ones or only one language. */
  listBlueprints(filter?: BlueprintFilter): Promise<BlueprintSummary[]>
  /** The material and tool catalogue, to name what a blueprint needs. */
  listMaterials(): Promise<Material[]>
  /** Empty, or (with `blueprintId`) a private copy of a blueprint the author may read (their own or a public one). */
  createBlueprint(input: NewBlueprintInput): Promise<Blueprint>
  /** Publishes a blueprint (every author can then list, read, add and merge it) or makes it private again. Owner only. */
  setVisibility(blueprintId: string, isPublic: boolean): Promise<Blueprint>
  /** Replaces what a blueprint says about itself. Owner only. */
  setDetails(blueprintId: string, details: DetailsInput): Promise<Blueprint>
  listHunts(): Promise<HuntSummary[]>
  /** Blank, or (with `blueprintId`) a copy of a blueprint the author may read (their own or a public one). */
  createHunt(input: HuntInput): Promise<Hunt>
  getHunt(id: string): Promise<Hunt>
  getBlueprint(id: string): Promise<Blueprint>

  // The content of a hunt or a blueprint is edited the same way, so these take either (a plan is a PlanRef).
  updatePlan(plan: PlanRef, input: PlanInput): Promise<Plan>
  deletePlan(plan: PlanRef): Promise<void>
  setStartScene(plan: PlanRef, sceneId: string): Promise<Plan>
  /** Replaces the roles players can take. */
  setCharacters(plan: PlanRef, characters: CharacterDefinition[]): Promise<Plan>
  /** Replaces the item definitions. */
  setItems(plan: PlanRef, items: ItemDefinition[]): Promise<Plan>
  /** Replaces the rules. An invalid rule comes back as an error whose path points at it (`$.interactions[0].on.type`). */
  setRules(plan: PlanRef, rules: RuleSet): Promise<Plan>

  connect(plan: PlanRef, fromSceneId: string, toSceneId: string, enforced: boolean): Promise<Connection>
  disconnect(plan: PlanRef, connectionId: string): Promise<void>
  /** Sets both settings of a connection at once. Without a condition, any condition it had is removed. */
  updateConnection(plan: PlanRef, connectionId: string, settings: { enforced: boolean; unlockWhen: Condition | null }): Promise<Connection>
  /**
   * What the validator finds: scenes nobody can reach, locks that cannot open, unknown items, and, for a hunt only, the to-do
   * list (every field still empty, a start scene without a role picker). A blueprint never reports what is missing.
   */
  validatePlan(plan: PlanRef): Promise<ValidationIssue[]>

  addScene(plan: PlanRef, input: SceneInput): Promise<Scene>
  updateScene(plan: PlanRef, sceneId: string, input: SceneInput): Promise<Scene>
  removeScene(plan: PlanRef, sceneId: string): Promise<void>
  setBlocks(plan: PlanRef, sceneId: string, blocks: Block[]): Promise<Scene>
  setSetupBlocks(plan: PlanRef, sceneId: string, blocks: SetupBlock[]): Promise<Scene>

  /** Uploads an image to Media. A Blueprint can only use public images; a Hunt may use its author's private photos too. */
  uploadImage(file: File, visibility: 'public' | 'private'): Promise<UploadedImage>
  /** Where the author's browser can show an uploaded image (the author's cookie opens even private ones). */
  mediaUrl(mediaId: string, variant: 'thumb' | 'display'): string

  /** Copies the chosen scenes (with what they need) into a new blueprint. Private images are left empty; the report says what else stayed behind. */
  liftScenes(huntId: string, input: { sceneIds: string[]; title: string; description: string | null }): Promise<LiftResult>
  /** Adds a copy of a blueprint to the hunt. The scenes arrive unconnected; the same blueprint can be added again. */
  addBlueprint(huntId: string, blueprintId: string): Promise<AddedBlueprint>
  /**
   * Merges one scene of a blueprint (the author's own or a public one) into a scene of this plan: its blocks and setup blocks
   * go at the end, and what it needs (items, roles, rules) is added. What reached outside that scene comes back as `leftOut`.
   */
  mergeScene(plan: PlanRef, sceneId: string, source: { blueprintId: string; sceneId: string }): Promise<MergeResult>

  /** Scenes get their card as they are made; this only repairs, and never changes a token. */
  syncEntryPoints(id: string): Promise<Hunt>
  /** Replaces the secret in the "new session" code, so a printed code that leaked stops working. Scene cards are unaffected. */
  regenerateStartToken(id: string): Promise<Hunt>
  /** How many games may run at once when started from the QR code (1 to 50). */
  setMaxActiveSessions(id: string, max: number): Promise<Hunt>
  listSessions(huntId: string): Promise<Session[]>
  startSession(huntId: string): Promise<Session>
  endSession(sessionId: string): Promise<void>
}
