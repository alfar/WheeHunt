import type { Interaction } from '../../api/types'
import { readCondition } from './conditions'

type Obj = Record<string, unknown>

const isObject = (value: unknown): value is Obj => typeof value === 'object' && value !== null && !Array.isArray(value)

const hasOnly = (value: Obj, keys: string[]) => Object.keys(value).every((k) => keys.includes(k))

// ---- Triggers ----

/** What the simple editor can start a rule with. (A timer is not offered: nothing in a game fires one yet.) */
export type TriggerKind = 'sceneOpened' | 'puzzleSolved' | 'codeEntered' | 'itemUsed'

export const triggerKinds: TriggerKind[] = ['sceneOpened', 'puzzleSolved', 'codeEntered', 'itemUsed']

export const isTriggerKind = (value: unknown): value is TriggerKind => triggerKinds.includes(value as TriggerKind)

export function newTrigger(kind: TriggerKind): Obj {
  return kind === 'itemUsed' ? { type: kind, item: '' } : { type: kind }
}

const triggerKeys: Record<TriggerKind, string[]> = {
  sceneOpened: ['type', 'scene'],
  puzzleSolved: ['type', 'puzzle'],
  codeEntered: ['type', 'puzzle', 'code'],
  itemUsed: ['type', 'item', 'on'],
}

// ---- Effects ----

export type EffectKind = 'revealText' | 'revealLetter' | 'grantItem' | 'createItem' | 'consumeItem' | 'moveCharacter' | 'setFlag'

export const effectKinds: EffectKind[] = ['revealText', 'revealLetter', 'grantItem', 'createItem', 'consumeItem', 'moveCharacter', 'setFlag']

/** Which simple kind an effect is, or null when it is something the simple editor does not build (or has extras). */
export function effectKind(effect: unknown): EffectKind | null {
  if (!isObject(effect)) return null
  switch (effect.type) {
    case 'reveal':
      if (!hasOnly(effect, ['type', 'kind', 'content'])) return null
      return effect.kind === 'text' ? 'revealText' : effect.kind === 'letter' ? 'revealLetter' : null
    case 'grantItem': return hasOnly(effect, ['type', 'item', 'count']) ? 'grantItem' : null
    case 'createItem': return hasOnly(effect, ['type', 'item', 'count']) ? 'createItem' : null
    case 'consumeItem': return hasOnly(effect, ['type', 'item', 'count']) ? 'consumeItem' : null
    case 'moveCharacter': return hasOnly(effect, ['type', 'scene']) ? 'moveCharacter' : null
    case 'setState': {
      const ref = isObject(effect.ref) ? effect.ref : null
      return ref && ref.scope === 'hunt' && hasOnly(ref, ['scope', 'name']) && effect.value === true && hasOnly(effect, ['type', 'ref', 'value'])
        ? 'setFlag'
        : null
    }
    default: return null
  }
}

export function newEffect(kind: EffectKind): Obj {
  switch (kind) {
    case 'revealText': return { type: 'reveal', kind: 'text', content: '' }
    case 'revealLetter': return { type: 'reveal', kind: 'letter', content: '' }
    case 'grantItem': return { type: 'grantItem', item: '' }
    case 'createItem': return { type: 'createItem', item: '' }
    case 'consumeItem': return { type: 'consumeItem', item: '' }
    case 'moveCharacter': return { type: 'moveCharacter', scene: '' }
    case 'setFlag': return { type: 'setState', ref: { scope: 'hunt', name: '' }, value: true }
  }
}

// ---- Interactions ----

/**
 * Whether the simple editor can show a rule without losing anything. Anything it cannot (a timer, "otherwise"
 * effects, a condition outside the builder, an effect with extras) stays as it is and is edited in the advanced
 * view, so switching views never changes a rule by accident.
 */
export function isSimple(interaction: Interaction): boolean {
  const on = interaction.on
  if (!isObject(on) || !isTriggerKind(on.type) || !hasOnly(on, triggerKeys[on.type])) return false
  if (on.type === 'itemUsed' && on.on !== undefined) {
    const target = on.on
    if (!isObject(target) || Object.keys(target).length !== 1 || (typeof target.puzzle !== 'string' && typeof target.scene !== 'string')) return false
  }

  if (!hasOnly(interaction as unknown as Obj, ['id', 'on', 'when', 'effects'])) return false
  if (readCondition(interaction.when) === null) return false
  return interaction.effects.every((e) => effectKind(e) !== null)
}

export const newInteraction = (): Interaction => ({
  id: `rule-${crypto.randomUUID().slice(0, 8)}`,
  on: newTrigger('puzzleSolved'),
  effects: [],
})

/** A short name for a rule that is not simple, for the card that stands in for it. */
export function triggerName(interaction: Interaction): string {
  const type = interaction.on?.type
  return typeof type === 'string' ? type : '?'
}
