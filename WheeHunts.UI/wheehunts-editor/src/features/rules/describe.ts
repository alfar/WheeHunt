import type { Condition } from '../../api/types'
import type { MessageKey } from '../../i18n/I18n'
import { readCondition, type SimpleCondition } from './conditions'
import type { PlanRefs } from './refs'

type Say = (key: MessageKey, params?: Record<string, string | number>) => string

/**
 * A condition as one plain sentence ("the puzzle Code word is solved and you have the key"), for showing it before
 * the builder is opened. A condition the builder cannot show exactly is called "a custom condition".
 */
export function describeCondition(condition: Condition | null | undefined, refs: PlanRefs, say: Say): string {
  const draft = readCondition(condition)
  if (!draft) return say('condition.say.custom')
  if (draft.parts.length === 0) return say('condition.say.none')
  const joiner = say(draft.join === 'all' ? 'condition.say.and' : 'condition.say.or')
  return draft.parts.map((p) => describePart(p, refs, say)).join(` ${joiner} `)
}

function describePart(part: SimpleCondition, refs: PlanRefs, say: Say): string {
  const scene = (id?: string) => refs.scenes.find((s) => s.id === id)?.title || say('condition.say.unset')
  const role = (id?: string) => refs.roles.find((r) => r.id === id)?.name || say('condition.say.unset')
  const item = (id?: string) => refs.items.find((i) => i.id === id)?.name || say('condition.say.unset')
  switch (part.kind) {
    case 'puzzleSolved': {
      const puzzle = refs.puzzles.find((p) => p.id === part.puzzle)
      return say('condition.say.puzzleSolved', { puzzle: puzzle ? (puzzle.hint || say(puzzle.typeLabel)) : say('condition.say.unset') })
    }
    case 'hasItem': return say('condition.say.hasItem', { count: part.count, item: item(part.item) })
    case 'flag': return say(part.set ? 'condition.say.flagSet' : 'condition.say.flagNotSet', { name: part.name || say('condition.say.unset') })
    case 'previousScene': return say('condition.say.previousScene', { scene: scene(part.scene) })
    case 'roleAt': return say('condition.say.roleAt', { role: part.role ? role(part.role) : say('condition.say.someRole'), scene: part.scene ? scene(part.scene) : say('condition.say.thisScene') })
    case 'isRole': return say('condition.say.isRole', { role: role(part.role) })
  }
}
