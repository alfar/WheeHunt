import type { BlueprintSummary } from '../../api/types'

/** What the blueprint browser narrows the list by. The blank value of each field means "do not filter on this". */
export interface BlueprintFilterState {
  text: string
  /** A language code, or empty for all. A blueprint that names no language always passes. */
  language: string
  scope: 'all' | 'mine' | 'others'
  /** The age of the child, or null. */
  age: number | null
  /** The longest preparation in minutes the author accepts, or null. */
  maxPrep: number | null
  reusable: boolean
  /** Catalogue ids of the materials and tools the author has at hand. Empty means do not filter. */
  have: readonly string[]
}

export const noFilter = (language = ''): BlueprintFilterState => ({
  text: '', language, scope: 'all', age: null, maxPrep: null, reusable: false, have: [],
})

/** Whether any field differs from "show everything" in the given language. */
export function isFiltering(f: BlueprintFilterState, language = ''): boolean {
  return f.text.trim() !== '' || f.language !== language || f.scope !== 'all' || f.age !== null
    || f.maxPrep !== null || f.reusable || f.have.length > 0
}

/**
 * Whether a blueprint passes the filter. A blueprint that says nothing about a detail (no ages, no preparation time) is not
 * ruled out by a filter on it: only one that says it does not fit is. "Can be used again" is the exception, because
 * it is only true when the owner said so.
 */
export function matchesFilter(b: BlueprintSummary, f: BlueprintFilterState): boolean {
  const text = f.text.trim().toLowerCase()
  if (text && !`${b.title} ${b.description ?? ''}`.toLowerCase().includes(text)) return false
  if (f.language && b.language && b.language.toLowerCase() !== f.language.toLowerCase()) return false
  const mine = b.mine !== false
  if (f.scope === 'mine' && !mine) return false
  if (f.scope === 'others' && mine) return false

  const d = b.details
  if (f.age !== null && d && (d.ageMin !== null && f.age < d.ageMin || d.ageMax !== null && f.age > d.ageMax)) return false
  if (f.maxPrep !== null && d && d.prepMinutes !== null && d.prepMinutes > f.maxPrep) return false
  if (f.reusable && !d?.reusable) return false
  if (f.have.length > 0 && d && d.materials.some((m) => !m.optional && !f.have.includes(m.id))) return false
  return true
}
