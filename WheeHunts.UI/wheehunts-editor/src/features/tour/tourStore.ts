import { useSyncExternalStore } from 'react'

// What the guided tours remember, and which one is running. Kept in the browser (like the player address), not on the
// account: a new browser is offered the tours again, which is fine. Not a secret and not personal.

export const tourIds = [
  // Screens and dialogs.
  'editor', 'scene', 'play', 'share',
  // The panels on the right: beside the scene map (scene, connection, role, item, rules) and in the scene editor (block, setup step).
  'scenePanel', 'connectionPanel', 'rolePanel', 'itemPanel', 'rulesPanel', 'blockPanel', 'setupPanel',
] as const
export type TourId = (typeof tourIds)[number]

/** `done`: taken to the end. `dismissed`: skipped part-way, or "don't ask again". Either way it is not offered again. */
export type Seen = 'done' | 'dismissed'

const KEY = 'wheehunts.tours'

interface State {
  seen: Partial<Record<TourId, Seen>>
  /** The tour on screen, if any. Only one at a time, and no offers while one runs. */
  running: TourId | null
  /** A replay asked for with the Tour button; the tour of that id picks it up. */
  request: TourId | null
  /** The tours that are on screen, in the order they appeared. Only the latest one with something to offer shows its offer. */
  mounted: readonly TourId[]
}

/** Reads what is stored, ignoring anything that is not a known tour with a known value (old, edited or corrupt data). */
export function parseSeen(raw: string | null): State['seen'] {
  const result: State['seen'] = {}
  try {
    const parsed: unknown = raw ? JSON.parse(raw) : null
    if (parsed && typeof parsed === 'object') {
      for (const id of tourIds) {
        const value = (parsed as Record<string, unknown>)[id]
        if (value === 'done' || value === 'dismissed') result[id] = value
      }
    }
  } catch {
    // not JSON: start fresh
  }
  return result
}

function load(): State['seen'] {
  try {
    return parseSeen(localStorage.getItem(KEY))
  } catch {
    return {}
  }
}

let state: State = { seen: load(), running: null, request: null, mounted: [] }
const listeners = new Set<() => void>()

function set(patch: Partial<State>) {
  state = { ...state, ...patch }
  listeners.forEach((listener) => listener())
}

const subscribe = (listener: () => void) => {
  listeners.add(listener)
  return () => { listeners.delete(listener) }
}

export const useTourState = () => useSyncExternalStore(subscribe, () => state)

export function markSeen(id: TourId, how: Seen) {
  const seen = { ...state.seen, [id]: how }
  try {
    localStorage.setItem(KEY, JSON.stringify(seen))
  } catch {
    // storage unavailable: it is offered again after a reload
  }
  set({ seen })
}

export const setRunning = (running: TourId | null) => set({ running })
export const requestTour = (id: TourId) => set({ request: id })
export const clearRequest = () => set({ request: null })

export const mountTour = (id: TourId) => set({ mounted: [...state.mounted, id] })
export function unmountTour(id: TourId) {
  const at = state.mounted.lastIndexOf(id)
  if (at >= 0) set({ mounted: state.mounted.filter((_, i) => i !== at) })
}

/**
 * The one tour whose offer shows now, or null. Never while a tour runs; and when several screens are open at once (a
 * panel over the editor, a dialog over the editor), the latest one that has not been seen or turned down. The others
 * wait, and show when it has been answered or is gone.
 */
export function offeredTour(s: State): TourId | null {
  if (s.running !== null) return null
  for (let i = s.mounted.length - 1; i >= 0; i--) {
    if (s.seen[s.mounted[i]] === undefined) return s.mounted[i]
  }
  return null
}

/** For tests and stories: forget everything. */
export function resetTours() {
  try {
    localStorage.removeItem(KEY)
  } catch {
    // nothing to remove
  }
  set({ seen: {}, running: null, request: null, mounted: state.mounted })
}
