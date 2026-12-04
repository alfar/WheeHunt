import type { ReactNode } from 'react'
import type { AttemptResult, BlockView } from '../api/types'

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
