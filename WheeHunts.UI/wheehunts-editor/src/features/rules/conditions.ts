import type { Condition } from '../../api/types'

/**
 * The few kinds of condition the simple editor builds, which cover what most plans need. A condition outside these
 * (a date window, a cooldown, a character attribute, "not", nesting) is edited as JSON, and the builder leaves it alone.
 */
export type SimpleCondition =
  | { kind: 'puzzleSolved'; puzzle?: string }
  | { kind: 'hasItem'; item?: string; count: number; at: ItemPlace; scene?: string }
  | { kind: 'flag'; name: string; set: boolean }
  | { kind: 'previousScene'; scene?: string }
  /**
   * A role is at a scene (`characterAt`). No role means "another role than the one playing", or, with `current`, the
   * one playing. No scene means the scene being shown. `current` also requires the named role to be the one playing.
   */
  | { kind: 'roleAt'; role?: string; scene?: string; current: boolean }
  /** The one playing has this role (`isCharacter`). */
  | { kind: 'isRole'; role?: string }

/** Where an item is looked for: with the current role, on the floor of the current scene, or on the floor of a chosen scene. */
export type ItemPlace = 'me' | 'here' | 'scene'

export type ConditionKind = SimpleCondition['kind']

export const conditionKinds: ConditionKind[] = ['puzzleSolved', 'hasItem', 'flag', 'previousScene', 'roleAt', 'isRole']

export interface ConditionDraft {
  /** With more than one part: whether all of them or any one of them must hold. */
  join: 'all' | 'any'
  parts: SimpleCondition[]
}

export const newCondition = (kind: ConditionKind): SimpleCondition => {
  switch (kind) {
    case 'puzzleSolved': return { kind }
    case 'hasItem': return { kind, count: 1, at: 'me' }
    case 'flag': return { kind, name: '', set: true }
    case 'previousScene': return { kind }
    case 'roleAt': return { kind, current: false }
    case 'isRole': return { kind }
  }
}

type Obj = Record<string, unknown>

const isObject = (value: unknown): value is Obj => typeof value === 'object' && value !== null && !Array.isArray(value)

const hasOnly = (value: Obj, keys: string[]) => Object.keys(value).every((k) => keys.includes(k))

const isEq = (value: Obj) => value.op === undefined || value.op === 'eq'

/** The holder of an item condition as a place, or null for a holder the builder does not offer (a named role). */
function readPlace(by: unknown): { at: ItemPlace; scene?: string } | null {
  if (by === undefined || by === 'currentCharacter') return { at: 'me' }
  if (by === 'currentScene') return { at: 'here' }
  if (isObject(by) && typeof by.scene === 'string' && hasOnly(by, ['scene'])) return { at: 'scene', scene: by.scene }
  return null
}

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

  if (condition.type === 'hasItem' && typeof condition.item === 'string' && hasOnly(condition, ['type', 'item', 'count', 'by'])) {
    const count = condition.count === undefined ? 1 : condition.count
    const place = readPlace(condition.by)
    if (typeof count === 'number' && Number.isInteger(count) && count >= 1 && place) {
      return { kind: 'hasItem', item: condition.item, count, ...place }
    }
  }

  if (condition.type === 'previousScene' && typeof condition.scene === 'string' && hasOnly(condition, ['type', 'scene'])) {
    return { kind: 'previousScene', scene: condition.scene }
  }

  if (
    condition.type === 'characterAt' && hasOnly(condition, ['type', 'character', 'scene', 'current'])
    && (condition.character === undefined || typeof condition.character === 'string')
    && (condition.scene === undefined || typeof condition.scene === 'string')
    && (condition.current === undefined || typeof condition.current === 'boolean')
  ) {
    return { kind: 'roleAt', role: condition.character, scene: condition.scene, current: condition.current === true }
  }

  if (condition.type === 'isCharacter' && typeof condition.character === 'string' && hasOnly(condition, ['type', 'character'])) {
    return { kind: 'isRole', role: condition.character }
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
    case 'hasItem': return !!part.item && (part.at !== 'scene' || !!part.scene)
    case 'flag': return part.name.trim() !== ''
    case 'previousScene': return !!part.scene
    case 'roleAt': return true
    case 'isRole': return !!part.role
  }
}

function writePart(part: SimpleCondition): Condition {
  switch (part.kind) {
    case 'puzzleSolved': return { type: 'state', ref: { scope: 'puzzle', id: part.puzzle, name: 'solved' }, value: true }
    case 'hasItem': {
      const condition: Condition = { type: 'hasItem', item: part.item }
      if (part.count > 1) condition.count = part.count
      if (part.at === 'here') condition.by = 'currentScene'
      if (part.at === 'scene') condition.by = { scene: part.scene }
      return condition
    }
    case 'flag':
      return part.set
        ? { type: 'state', ref: { scope: 'hunt', name: part.name.trim() }, value: true }
        : { type: 'state', ref: { scope: 'hunt', name: part.name.trim() }, op: 'ne', value: true }
    case 'previousScene': return { type: 'previousScene', scene: part.scene }
    case 'roleAt': {
      const condition: Condition = { type: 'characterAt' }
      if (part.role) condition.character = part.role
      if (part.scene) condition.scene = part.scene
      if (part.current) condition.current = true
      return condition
    }
    case 'isRole': return { type: 'isCharacter', character: part.role }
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
