import type { ReactNode } from 'react'
import type { ImageView } from './MediaImage'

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

/** One pile of an item as the server sends it, for the status blocks (and the player's inventory lists). */
export interface ItemStack {
  /** The id rules use. */
  item: string
  count: number
  /** What the Blueprint defines for the item (the id stands in for the name when it defines nothing). */
  name: string
  description: string | null
  /** A resolved picture, or null for none (no icon, or a slot the Hunt has no photo for). */
  icon: ImageView | null
}

/** "solved", "wrong" or "progress"; `feedback` is a stable code such as "wrong". */
export interface AttemptResult {
  status: 'solved' | 'wrong' | 'progress'
  feedback: string | null
}

/**
 * Every block is a pure view: it shows what the server chose to send (`block.content`) and reports what the
 * player does through `onAttempt`. It knows nothing about the server, so a story can render it with static data.
 */
export interface BlockProps {
  block: BlockView
  /** Sends the player's attempt. Resolves with the outcome, or null when it could not be sent. */
  onAttempt: (input: unknown) => Promise<AttemptResult | null>
  /** For a container: its children, already drawn, by area. The renderer prepares them, so a container never recurses itself. */
  areas?: Record<string, ReactNode>
}

/** Reads a string from a block's loosely typed content. */
export const str = (content: Record<string, unknown>, key: string): string | null =>
  typeof content[key] === 'string' ? (content[key] as string) : null
