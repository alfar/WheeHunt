import type { Block, Blueprint } from '../../api/types'
import type { MessageKey } from '../../i18n/I18n'
import { findBlockType } from '../blocks/blockTypes'

/** A puzzle (an interactive block) somewhere in the plan: what rules call a "puzzle id" is the id of this block. */
export interface PuzzleRef {
  /** The block id, which is what rules and locks store. */
  id: string
  sceneId: string
  sceneTitle: string
  /** The label of the block type ("Code word"). */
  typeLabel: MessageKey
  /** What the author wrote on it (its prompt), to tell two of the same kind apart. Empty when it has none. */
  hint: string
  type: string
}

/** Everything a rule or a lock can point at, taken from the plan as it is being edited. */
export interface PlanRefs {
  scenes: { id: string; title: string }[]
  puzzles: PuzzleRef[]
  items: { id: string; name: string }[]
  roles: { id: string; name: string }[]
}

export const noRefs: PlanRefs = { scenes: [], puzzles: [], items: [], roles: [] }

const walk = (blocks: Block[]): Block[] =>
  blocks.flatMap((b) => [b, ...Object.values(b.children ?? {}).flatMap(walk)])

/** The puzzles of one scene, including the ones inside containers. */
export function puzzlesOf(scene: { id: string; title: string; blocks: Block[] }): PuzzleRef[] {
  return walk(scene.blocks)
    .filter((b) => findBlockType(b.type)?.interactive)
    .map((b) => {
      const prompt = b.config.prompt
      return {
        id: b.id,
        sceneId: scene.id,
        sceneTitle: scene.title,
        typeLabel: findBlockType(b.type)!.label,
        hint: typeof prompt === 'string' ? prompt.slice(0, 40) : '',
        type: b.type,
      }
    })
}

export function planRefs(plan: Pick<Blueprint, 'scenes' | 'items' | 'characters'>): PlanRefs {
  return {
    scenes: plan.scenes.map((s) => ({ id: s.id, title: s.title })),
    puzzles: plan.scenes.flatMap(puzzlesOf),
    items: plan.items.map((i) => ({ id: i.id, name: i.name })),
    roles: plan.characters.map((c) => ({ id: c.id, name: c.name })),
  }
}
