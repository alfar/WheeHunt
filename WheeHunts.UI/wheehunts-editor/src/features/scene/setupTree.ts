import type { Block, SetupBlock } from '../../api/types'
import { addBlock, duplicateBlock, heightOf, maxDepth, removeBlock, updateBlock, type Destination, moveBlock } from '../blocks/blockTree'

// A setup block is a block with a section, and its children (inside a `handout`, `columns` or `box` block) are laid out like the children of a
// player's container, so the tree helpers of the players' blocks do the work. The section rides along untouched.
const asBlocks = (blocks: SetupBlock[]) => blocks as unknown as Block[]
const asSetup = (blocks: Block[]) => blocks as unknown as SetupBlock[]

/**
 * The areas of a setup block that holds others, in the order they print: the two columns, or the one area of a handout and of a
 * box (the box's `output` area is for the players, so a handout does not use it). Empty for a block that holds nothing.
 */
export const areasOf = (type: string): string[] => (type === 'columns' ? ['left', 'right'] : type === 'handout' || type === 'box' ? ['default'] : [])

/** The types of the blocks around a block, outermost first (empty at the top level, or when there is no such block). */
export function ancestorTypes(blocks: SetupBlock[], id: string): string[] {
  for (const b of blocks) {
    if (b.id === id) return []
    const inside = Object.values(b.children ?? {}).flat()
    if (flattenSetup(inside).some((x) => x.id === id)) return [b.type, ...ancestorTypes(inside, id)]
  }
  return []
}

/**
 * The pages of the handout section, in order. A `handout` block is one page holding its blocks; blocks loose in the section
 * (from before handouts existed) that follow each other share one page. Two pages never go on the same sheet.
 */
export function handoutPages(blocks: SetupBlock[]): { key: string; blocks: SetupBlock[] }[] {
  const pages: { key: string; blocks: SetupBlock[] }[] = []
  let loose: { key: string; blocks: SetupBlock[] } | null = null
  for (const b of blocks.filter((x) => x.section === 'handout')) {
    if (b.type === 'handout') {
      loose = null
      pages.push({ key: b.id, blocks: b.children?.default ?? [] })
    } else if (loose) {
      loose.blocks.push(b)
    } else {
      loose = { key: b.id, blocks: [b] }
      pages.push(loose)
    }
  }
  return pages
}

/**
 * Where a block of a handout may be moved to: another page, or a column or box on any page, other than where it is. Not the top level
 * (only handouts go there), never into itself, and the same rules as adding: no handout inside anything, no columns inside columns and
 * no box inside a box, however deep, and no deeper than the server allows.
 */
export function setupDestinations(blocks: SetupBlock[], id: string): Destination[] {
  const moving = findSetup(blocks, id)
  if (!moving || moving.section !== 'handout' || moving.type === 'handout') return []
  const movingBlock = moving as unknown as Block
  const held = new Set(flattenSetup([moving]).map((b) => b.type))
  const height = heightOf(movingBlock)
  const inside = new Set(flattenSetup([moving]).map((b) => b.id))
  const result: Destination[] = []
  const visit = (list: SetupBlock[], depth: number, around: string[]) => {
    for (const container of list) {
      const areas = areasOf(container.type)
      if (areas.length === 0 || inside.has(container.id)) continue
      const types = [...around, container.type]
      const allowed = depth + height <= maxDepth && !(['columns', 'box'] as const).some((type) => held.has(type) && types.includes(type))
      for (const area of areas) {
        const kids = container.children?.[area] ?? []
        if (allowed && !kids.some((k) => k.id === id)) result.push({ parentId: container.id, area, parent: container as unknown as Block })
        visit(kids, depth + 1, types)
      }
    }
  }
  visit(blocks.filter((b) => b.section === 'handout'), 1, [])
  return result
}

/** The top-level block of the handout section that holds the block with this id (or is it), if it is in that section. */
export const handoutOf = (blocks: SetupBlock[], id: string): SetupBlock | undefined =>
  blocks.find((b) => b.section === 'handout' && flattenSetup([b]).some((x) => x.id === id))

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

/** Puts a copy of a block, with all it holds and new ids, right after it. Returns a new list and the copy's id. */
export function duplicateSetup(blocks: SetupBlock[], id: string): { blocks: SetupBlock[]; copyId: string | null } {
  const { root, copyId } = duplicateBlock(asBlocks(blocks), id)
  return { blocks: asSetup(root), copyId }
}

/** Adds a block at the end of an area of a columns block. Returns a new list. */
export const addSetupChild = (blocks: SetupBlock[], parentId: string, area: string, child: SetupBlock): SetupBlock[] =>
  asSetup(addBlock(asBlocks(blocks), parentId, area, child as unknown as Block))

/** Moves a block to the end of an area of a handout, a columns or a box block. Returns a new list. */
export const moveSetup = (blocks: SetupBlock[], id: string, to: Pick<Destination, 'parentId' | 'area'>): SetupBlock[] =>
  asSetup(moveBlock(asBlocks(blocks), id, to))
