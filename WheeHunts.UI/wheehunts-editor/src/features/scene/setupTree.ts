import type { Block, SetupBlock } from '../../api/types'
import { addBlock, removeBlock, updateBlock } from '../blocks/blockTree'

// A setup block is a block with a section, and its children (inside a `columns` block) are laid out like the children of a
// player's container, so the tree helpers of the players' blocks do the work. The section rides along untouched.
const asBlocks = (blocks: SetupBlock[]) => blocks as unknown as Block[]
const asSetup = (blocks: Block[]) => blocks as unknown as SetupBlock[]

/** The areas of a setup `columns` block, in the order they print (the same as the server's `columns`). */
export const SETUP_AREAS = ['left', 'right'] as const

/** Every block of a list, containers and what they hold, depth first. */
export function flattenSetup(blocks: SetupBlock[]): SetupBlock[] {
  return blocks.flatMap((b) => [b, ...flattenSetup(Object.values(b.children ?? {}).flat())])
}

export const findSetup = (blocks: SetupBlock[], id: string): SetupBlock | undefined => flattenSetup(blocks).find((b) => b.id === id)

/** Whether a block is at the top level (it chooses its own section) rather than inside a columns block. */
export const isTopLevel = (blocks: SetupBlock[], id: string) => blocks.some((b) => b.id === id)

/** Replaces one block (found by id at any depth). Returns a new list. */
export const updateSetup = (blocks: SetupBlock[], id: string, replace: (block: SetupBlock) => SetupBlock): SetupBlock[] =>
  asSetup(updateBlock(asBlocks(blocks), id, (b) => replace(b as unknown as SetupBlock) as unknown as Block))

/** Removes one block and what it holds. Returns a new list. */
export const removeSetup = (blocks: SetupBlock[], id: string): SetupBlock[] => asSetup(removeBlock(asBlocks(blocks), id))

/** Adds a block at the end of an area of a columns block. Returns a new list. */
export const addSetupChild = (blocks: SetupBlock[], parentId: string, area: string, child: SetupBlock): SetupBlock[] =>
  asSetup(addBlock(asBlocks(blocks), parentId, area, child as unknown as Block))
