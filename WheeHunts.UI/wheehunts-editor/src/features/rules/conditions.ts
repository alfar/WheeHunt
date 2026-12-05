import type { Condition } from '../../api/types'

/**
 * The few kinds of condition the simple editor builds, which cover what most plans need. A condition outside these
 * (a date window, a cooldown, a character attribute, "not", nesting) is edited as JSON, and the builder leaves it alone.
 */
export type SimpleCondition =
  | { kind: 'puzzleSolved'; puzzle?: string }
  | { kind: 'hasItem'; item?: string; count: number }
  | { kind: 'flag'; name: string; set: boolean }
  | { kind: 'previousScene'; scene?: string }

export type ConditionKind = SimpleCondition['kind']

export const conditionKinds: ConditionKind[] = ['puzzleSolved', 'hasItem', 'flag', 'previousScene']

export interface ConditionDraft {
  /** With more than one part: whether all of them or any one of them must hold. */
  join: 'all' | 'any'
  parts: SimpleCondition[]
}

export const newCondition = (kind: ConditionKind): SimpleCondition => {
  switch (kind) {
    case 'puzzleSolved': return { kind }
    case 'hasItem': return { kind, count: 1 }
    case 'flag': return { kind, name: '', set: true }
    case 'previousScene': return { kind }
  }
}

type Obj = Record<string, unknown>

const isObject = (value: unknown): value is Obj => typeof value === 'object' && value !== null && !Array.isArray(value)

const hasOnly = (value: Obj, keys: string[]) => Object.keys(value).every((k) => keys.includes(k))

const isEq = (value: Obj) => value.op === undefined || value.op === 'eq'

/** One condition as a simple part, or null when it is not one of the simple kinds (or has anything extra on it). */
function readPart(condition: unknown): SimpleCondition | null {
  if (!isObject(condition)) return null
  const ref = isObject(condition.ref) ? condition.ref : null

  if (condition.type === 'state' && ref && hasOnly(condition, ['type', 'ref', 'op', 'value']) && condition.value === true) {
    if (isEq(condition) && ref.scope === 'puzzle' && ref.name === 'solved' && typeof ref.id === 'string' && hasOnly(ref, ['scope', 'id', 'name'])) {
      return { kind: 'puzzleSolved', puzzle: ref.id }
    }
    // A flag nobody has set yet reads as nothing, not as false, so "not set" means "is not true".
    if (ref.scope === 'hunt' && typeof ref.name === 'string' && hasOnly(ref, ['scope', 'name'])) {
      if (isEq(condition)) return { kind: 'flag', name: ref.name, set: true }
      if (condition.op === 'ne') return { kind: 'flag', name: ref.name, set: false }
    }
  }

  if (condition.type === 'hasItem' && typeof condition.item === 'string' && hasOnly(condition, ['type', 'item', 'count'])) {
    const count = condition.count === undefined ? 1 : condition.count
    if (typeof count === 'number' && Number.isInteger(count) && count >= 1) return { kind: 'hasItem', item: condition.item, count }
  }

  if (condition.type === 'previousScene' && typeof condition.scene === 'string' && hasOnly(condition, ['type', 'scene'])) {
    return { kind: 'previousScene', scene: condition.scene }
  }

  return null
}

/** The builder's view of a condition: an empty list for none, or null when the builder cannot show it exactly. */
export function readCondition(condition: Condition | null | undefined): ConditionDraft | null {
  if (condition === null || condition === undefined) return { join: 'all', parts: [] }

  const join = condition.type === 'all' ? 'all' : condition.type === 'any' ? 'any' : null
  if (join && hasOnly(condition, ['type', 'of']) && Array.isArray(condition.of)) {
    const parts = condition.of.map(readPart)
    if (parts.length === 0 || parts.some((p) => p === null)) return null
    return { join, parts: parts as SimpleCondition[] }
  }

  const part = readPart(condition)
  return part ? { join: 'all', parts: [part] } : null
}

/** Whether a part has everything the server needs. An unfinished part is left out of what is saved. */
export function isComplete(part: SimpleCondition): boolean {
  switch (part.kind) {
    case 'puzzleSolved': return !!part.puzzle
    case 'hasItem': return !!part.item
    case 'flag': return part.name.trim() !== ''
    case 'previousScene': return !!part.scene
  }
}

function writePart(part: SimpleCondition): Condition {
  switch (part.kind) {
    case 'puzzleSolved': return { type: 'state', ref: { scope: 'puzzle', id: part.puzzle, name: 'solved' }, value: true }
    case 'hasItem': return part.count > 1 ? { type: 'hasItem', item: part.item, count: part.count } : { type: 'hasItem', item: part.item }
    case 'flag':
      return part.set
        ? { type: 'state', ref: { scope: 'hunt', name: part.name.trim() }, value: true }
        : { type: 'state', ref: { scope: 'hunt', name: part.name.trim() }, op: 'ne', value: true }
    case 'previousScene': return { type: 'previousScene', scene: part.scene }
  }
}

/** The condition to save: none, the one part, or all or any of the finished parts. */
export function writeCondition(draft: ConditionDraft): Condition | null {
  const parts = draft.parts.filter(isComplete).map(writePart)
  if (parts.length === 0) return null
  return parts.length === 1 ? parts[0] : { type: draft.join, of: parts }
}

/** The names of the hunt flags that rules and locks already use, to suggest when typing one. */
export function flagNames(rules: { interactions?: { when?: Condition; effects: Obj[]; otherwise?: Obj[] }[] }, locks: (Condition | null | undefined)[]): string[] {
  const names = new Set<string>()

  const fromCondition = (c: unknown) => {
    if (!isObject(c)) return
    if (Array.isArray(c.of)) c.of.forEach(fromCondition)
    if (isObject(c.of)) fromCondition(c.of)
    const ref = isObject(c.ref) ? c.ref : null
    if (c.type === 'state' && ref?.scope === 'hunt' && typeof ref.name === 'string') names.add(ref.name)
  }

  for (const interaction of rules.interactions ?? []) {
    fromCondition(interaction.when)
    for (const effect of [...interaction.effects, ...(interaction.otherwise ?? [])]) {
      const ref = isObject(effect.ref) ? effect.ref : null
      if (effect.type === 'setState' && ref?.scope === 'hunt' && typeof ref.name === 'string') names.add(ref.name)
    }
  }

  locks.forEach(fromCondition)
  return [...names].sort()
}
