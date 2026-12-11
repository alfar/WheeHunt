// Hand-written to match the player contracts: src/WheeHunts.Domain/Play/PlayerView.cs and
// src/WheeHunts.Api/Contracts/PlayContracts.cs. A phone only ever sees what a block chooses to show:
// no answers and no rules.

// How a block and an attempt look is the blocks package's business (the editor's preview draws the same blocks).
import type { AttemptResult, BlockView, ItemStack } from 'wheehunts-blocks'
export type { AttemptResult, BlockView, ItemStack }

export type SessionStatus = 'Active' | 'Ended'

export interface CharacterView {
  id: string
  name: string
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
  /** Starts a new game from the hunt's "new session" code; the phone lands in the start scene. */
  start(startToken: string): Promise<JoinResponse>
  /** Whether a start code belongs to the hunt this phone is playing (so "continue" is worth offering). Starts nothing. */
  startMatches(startToken: string): Promise<boolean>
  poll(etag: string | null): Promise<PollResult>
  openScene(token: string): Promise<ActionResponse>
  attempt(blockId: string, input: unknown): Promise<ActionResponse>
  chooseCharacter(characterId: string): Promise<ActionResponse>
  take(item: string, count?: number): Promise<ActionResponse>
  drop(item: string, count?: number): Promise<ActionResponse>
}
