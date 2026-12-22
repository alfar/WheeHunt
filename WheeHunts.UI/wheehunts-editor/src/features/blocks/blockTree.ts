import type { Block } from '../../api/types'
import { findBlockType } from './blockTypes'

/** The server allows this many levels of containers (BlockParser.MaxDepth): a top-level block is level 1. */
export const maxDepth = 6

/** A place a block can be moved to: the top level, or one area of a container. */
export interface Destination {
  /** The container's id, or null for the top level of the scene. */
  parentId: string | null
  area: string
  /** The container itself; null for the top level. */
  parent: Block | null
}

export const destinationKey = (d: Pick<Destination, 'parentId' | 'area'>) => `${d.parentId ?? ''}/${d.area}`

/** Every block of a tree with its level, depth first. */
function* walk(blocks: Block[], depth = 1): Generator<{ block: Block; depth: number }> {
  for (const block of blocks) {
    yield { block, depth }
    for (const list of Object.values(block.children ?? {})) yield* walk(list, depth + 1)
  }
}

const find = (root: Block[], id: string): Block | undefined => {
  for (const { block } of walk(root)) if (block.id === id) return block
  return undefined
}

/** How many levels a block takes, itself included: 1 for a plain block, more with containers inside it. */
export const heightOf = (block: Block): number =>
  1 + Math.max(0, ...Object.values(block.children ?? {}).flatMap((list) => list.map(heightOf)))

/** The container a block sits in and the area it is in, or null at the top level. */
function placeOf(root: Block[], blockId: string): { parent: Block; area: string } | null {
  for (const { block } of walk(root)) {
    for (const [area, list] of Object.entries(block.children ?? {})) {
      if (list.some((c) => c.id === blockId)) return { parent: block, area }
    }
  }
  return null
}

/** The container areas a block may be moved to, other than where it already is. Never into itself or its own content. */
export function destinationsFor(root: Block[], blockId: string): Destination[] {
  const moving = find(root, blockId)
  if (!moving) return []

  const inside = new Set([...walk([moving])].map((w) => w.block.id))
  const types = new Set([...walk([moving])].map((w) => w.block.type))
  const height = heightOf(moving)
  const here = placeOf(root, blockId)

  const result: Destination[] = here ? [{ parentId: null, area: 'top', parent: null }] : []
  for (const { block: container, depth } of walk(root)) {
    const info = findBlockType(container.type)
    if (!info?.areas || inside.has(container.id)) continue
    if (depth + height > maxDepth) continue // the moved block, and what it holds, would end up too deep
    if (info.cannotHold?.some((type) => types.has(type))) continue
    for (const area of info.areas) {
      if (here?.parent.id === container.id && here.area === area.name) continue
      result.push({ parentId: container.id, area: area.name, parent: container })
    }
  }
  return result
}

/** Moves a block to the end of a destination. Returns a new tree; the input is not changed. */
export function moveBlock(root: Block[], blockId: string, to: Pick<Destination, 'parentId' | 'area'>): Block[] {
  const moving = find(root, blockId)
  if (!moving) return root

  const mapAreas = (block: Block, f: (list: Block[]) => Block[]): Block =>
    block.children ? { ...block, children: Object.fromEntries(Object.entries(block.children).map(([a, list]) => [a, f(list)])) } : block

  const without = (blocks: Block[]): Block[] =>
    blocks.filter((b) => b.id !== blockId).map((b) => mapAreas(b, without))

  const insert = (blocks: Block[]): Block[] =>
    blocks.map((b) => {
      const next = mapAreas(b, insert)
      return b.id === to.parentId
        ? { ...next, children: { ...next.children, [to.area]: [...(next.children?.[to.area] ?? []), moving] } }
        : next
    })

  const rest = without(root)
  return to.parentId === null ? [...rest, moving] : insert(rest)
}

/** Where a block sits: in which list of which container (none at the top level), and at what index. */
export interface Placement {
  block: Block
  parent: Block | null
  /** The area of `parent` this block is in; null at the top level. */
  area: string | null
  index: number
  siblings: Block[]
}

/** The blocks from the top level down to the block with this id, each with its place; null when there is no such block. */
export function chainTo(root: Block[], blockId: string): Placement[] | null {
  const search = (list: Block[], parent: Block | null, area: string | null): Placement[] | null => {
    for (let index = 0; index < list.length; index++) {
      const block = list[index]
      const here: Placement = { block, parent, area, index, siblings: list }
      if (block.id === blockId) return [here]
      for (const [childArea, children] of Object.entries(block.children ?? {})) {
        const rest = search(children, block, childArea)
        if (rest) return [here, ...rest]
      }
    }
    return null
  }
  return search(root, null, null)
}

const mapTree = (blocks: Block[], f: (list: Block[], owner: Block | null, area: string | null) => Block[], owner: Block | null = null, area: string | null = null): Block[] =>
  f(blocks, owner, area).map((b) => (b.children
    ? { ...b, children: Object.fromEntries(Object.entries(b.children).map(([a, list]) => [a, mapTree(list, f, b, a)])) }
    : b))

/** Replaces one block (found by id, at any depth). Returns a new tree. */
export const updateBlock = (root: Block[], blockId: string, replace: (block: Block) => Block): Block[] =>
  mapTree(root, (list) => list.map((b) => (b.id === blockId ? replace(b) : b)))

/** Removes one block, and what it holds. Returns a new tree. */
export const removeBlock = (root: Block[], blockId: string): Block[] =>
  mapTree(root, (list) => list.filter((b) => b.id !== blockId))

interface Cloneable { id: string; type: string; children?: Record<string, Cloneable[]> }

/**
 * A deep copy of a block with a new id for it and for every block inside it (ids are unique across the plan, and rules and locks
 * point at them). Everything else, the configuration and the condition, is copied as it is.
 */
export function cloneBlock<T extends Cloneable>(block: T): T {
  const copy = structuredClone(block)
  const renew = (b: Cloneable) => {
    b.id = `${b.type}-${crypto.randomUUID().slice(0, 8)}`
    for (const list of Object.values(b.children ?? {})) list.forEach(renew)
  }
  renew(copy)
  return copy
}

/** Puts a copy of a block (see `cloneBlock`) right after it, in the same list. Returns a new tree and the copy's id; the input is not changed. */
export function duplicateBlock(root: Block[], blockId: string): { root: Block[]; copyId: string | null } {
  let copyId: string | null = null
  const next = mapTree(root, (list) => {
    const at = list.findIndex((b) => b.id === blockId)
    if (at < 0) return list
    const copy = cloneBlock(list[at])
    copyId = copy.id
    return [...list.slice(0, at + 1), copy, ...list.slice(at + 1)]
  })
  return { root: next, copyId }
}

/** Moves a block one place earlier or later in its own list. Returns a new tree. */
export const shiftBlock = (root: Block[], blockId: string, by: -1 | 1): Block[] =>
  mapTree(root, (list) => {
    const from = list.findIndex((b) => b.id === blockId)
    const to = from + by
    if (from < 0 || to < 0 || to >= list.length) return list
    const next = [...list]
    ;[next[from], next[to]] = [next[to], next[from]]
    return next
  })

/** Adds a block at the end of the top level (`parentId` null) or of one area of a container. Returns a new tree. */
export function addBlock(root: Block[], parentId: string | null, area: string, block: Block): Block[] {
  if (parentId === null) return [...root, block]
  return updateBlock(root, parentId, (parent) => ({ ...parent, children: { ...parent.children, [area]: [...(parent.children?.[area] ?? []), block] } }))
}
