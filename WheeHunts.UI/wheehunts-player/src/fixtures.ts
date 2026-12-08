import {
  codeWordBlock, coins, currentCharacterBlock, inventoryBlock, roomItemsBlock, rope, spriteTorch, textBlock,
} from 'wheehunts-blocks/fixtures'
import type { PlayerView } from './api/types'

// Example data for the player's own stories. The block examples live in the blocks package (wheehunts-blocks/fixtures).

export const sampleView = (patch: Partial<PlayerView> = {}): PlayerView => ({
  sessionId: 'sample',
  status: 'Active',
  version: 3,
  title: 'Summer treasure hunt',
  character: { id: 'knight', name: 'The Knight' },
  characters: [{ id: 'knight', name: 'The Knight' }, { id: 'mage', name: 'The Mage' }],
  scene: {
    id: 'garden',
    // The screen has no fixed chrome: who you are and what you carry show because the plan placed these blocks.
    blocks: [
      textBlock('The garden gate', 'heading', 't1'),
      currentCharacterBlock(),
      textBlock('Welcome, adventurers! Find the red container that carries water.', 'body', 't2'),
      codeWordBlock(),
      inventoryBlock(),
      roomItemsBlock(),
    ],
  },
  inventory: [rope, coins],
  sceneItems: [spriteTorch],
  journal: [{ seq: 1, kind: 'text', content: 'A note: "Go to the shed."', seconds: null, at: '2026-12-01T10:00:00Z' }],
  ...patch,
})
