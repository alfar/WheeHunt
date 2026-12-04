// Hand-written to match the player contracts: src/WheeHunts.Domain/Play/PlayerView.cs and
// src/WheeHunts.Api/Contracts/PlayContracts.cs. A phone only ever sees what a block chooses to show:
// no answers and no rules.

export type SessionStatus = 'Active' | 'Ended'

export interface CharacterView {
  id: string
  name: string
}

export interface ItemStack {
  /** The id rules use. */
  item: string
  count: number
  /** What the Blueprint defines for the item (the id stands in for the name when it defines nothing). */
  name: string
  description: string | null
  /** A resolved picture, or null for none (no icon, or a slot the Hunt has no photo for). */
  icon: { url?: string | null; sprite?: { columns: number; rows: number; index: number } } | null
}

/** A drawn block. `content` is whatever the block's puzzle type shows; its shape depends on `type`. */
export interface BlockView {
  id: string
  type: string
  interactive: boolean
  solved: boolean
  content: Record<string, unknown>
  /** For a container (`box`, `columns`): the blocks this phone may see, by area. A hidden child is not here at all. */
  children?: Record<string, BlockView[]>
}

export interface SceneView {
  id: string
  blocks: BlockView[]
}

export interface JournalEntry {
  seq: number
  kind: string
  content: string | null
  seconds: number | null
  at: string
}

export interface PlayerView {
  sessionId: string
  status: SessionStatus
  version: number
  title: string
  character: CharacterView | null
  characters: CharacterView[]
  scene: SceneView | null
  inventory: ItemStack[]
  sceneItems: ItemStack[]
  journal: JournalEntry[]
}

/** "solved", "wrong" or "progress"; `feedback` is a stable code such as "wrong". */
export interface AttemptResult {
  status: 'solved' | 'wrong' | 'progress'
  feedback: string | null
}

export interface ActionResponse {
  view: PlayerView
  attempt: AttemptResult | null
}

export interface JoinResponse {
  deviceToken: string
  view: PlayerView
}

/** The result of a poll: nothing new (304), or the fresh view with the ETag to send next time. */
export type PollResult = { changed: false } | { changed: true; view: PlayerView; etag: string | null }

/** Everything the phone needs from the server. The device token is held by the implementation. */
export interface PlayApi {
  join(joinCode: string): Promise<JoinResponse>
  poll(etag: string | null): Promise<PollResult>
  openScene(token: string): Promise<ActionResponse>
  attempt(blockId: string, input: unknown): Promise<ActionResponse>
  chooseCharacter(characterId: string): Promise<ActionResponse>
  take(item: string, count?: number): Promise<ActionResponse>
  drop(item: string, count?: number): Promise<ActionResponse>
}
