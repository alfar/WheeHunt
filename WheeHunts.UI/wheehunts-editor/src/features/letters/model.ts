// The `letter-grid` handout block: a grid of letters with a word hidden in it, and a mask that shows only the word.
// The server checks that the word sits where `positions` says (LetterGrid.cs); the filler letters are made here.

export const MAX_SIZE = 12
export const MAX_WORD = 30
export type MaskKind = 'cutout' | 'marked'

export interface LetterGridConfig {
  word: string
  columns: number
  rows: number
  /** The whole grid in reading order, one character per square. */
  letters: string
  /** The squares (0-based, ascending) that hold the letters of the word. */
  positions: number[]
  mask: MaskKind
}

// How often each letter is used in the language (per mille, roughly). Filler drawn by these looks like text, so the word hides.
const FREQUENCY: Record<string, Record<string, number>> = {
  da: {
    e: 155, r: 90, n: 75, t: 69, a: 60, i: 60, d: 58, s: 58, l: 52, o: 46, g: 46, m: 38, k: 32, f: 24, v: 23, u: 20, b: 20,
    h: 16, p: 17, j: 9, y: 7, æ: 7, å: 6, ø: 6, c: 2, z: 1, x: 1, w: 1, q: 1,
  },
  en: {
    e: 127, t: 91, a: 82, o: 75, i: 70, n: 67, s: 63, h: 61, r: 60, d: 43, l: 40, c: 28, u: 28, m: 24, w: 24, f: 22, g: 20,
    y: 20, p: 19, b: 15, v: 10, k: 8, j: 2, x: 2, q: 1, z: 1,
  },
}

const table = (language: string) => FREQUENCY[language] ?? FREQUENCY.en

/** A letter drawn by how often the language uses it. `random` is 0 up to (not including) 1. */
export function fillerLetter(language: string, random: () => number = Math.random): string {
  const entries = Object.entries(table(language))
  let pick = random() * entries.reduce((sum, [, weight]) => sum + weight, 0)
  for (const [letter, weight] of entries) {
    pick -= weight
    if (pick < 0) return letter.toUpperCase()
  }
  return 'E'
}

export const cleanWord = (text: string) => [...text].filter((c) => c.toLowerCase() !== c.toUpperCase()).join('').toUpperCase().slice(0, MAX_WORD)

/**
 * A grid for a word: the letters of the word on random squares, in reading order, and every other square filler. The
 * result is stored, so a sheet that was printed never changes when this is tuned.
 */
export function makeGrid(word: string, columns: number, rows: number, mask: MaskKind, language: string, random: () => number = Math.random): LetterGridConfig {
  const clean = cleanWord(word)
  const size = columns * rows
  const letters = Array.from({ length: size }, () => fillerLetter(language, random))
  // Choose as many distinct squares as the word has letters (a partial shuffle), then put the letters on them in reading order.
  const squares = Array.from({ length: size }, (_, i) => i)
  const count = Math.min(clean.length, size)
  for (let i = 0; i < count; i++) {
    const j = i + Math.floor(random() * (size - i))
    ;[squares[i], squares[j]] = [squares[j], squares[i]]
  }
  const positions = squares.slice(0, count).sort((a, b) => a - b)
  positions.forEach((p, i) => { letters[p] = clean[i] })
  return { word: clean.slice(0, count), columns, rows, letters: letters.join(''), positions, mask }
}

export const newLetterGrid = (language: string): LetterGridConfig => makeGrid('', 6, 6, 'cutout', language)

/** What a `letter-grid` block says, with anything unusable replaced by a default. */
export function readLetterGrid(config: Record<string, unknown>): LetterGridConfig {
  const size = (v: unknown) => (typeof v === 'number' && Number.isInteger(v) ? Math.min(MAX_SIZE, Math.max(1, v)) : 6)
  const columns = size(config.columns)
  const rows = size(config.rows)
  const letters = typeof config.letters === 'string' ? config.letters : ''
  const positions = Array.isArray(config.positions) ? config.positions.filter((p): p is number => Number.isInteger(p) && p >= 0 && p < columns * rows) : []
  return {
    word: typeof config.word === 'string' ? config.word : '',
    columns,
    rows,
    letters: letters.padEnd(columns * rows, ' ').slice(0, columns * rows),
    positions,
    mask: config.mask === 'marked' ? 'marked' : 'cutout',
  }
}

export const letterGridConfig = (g: LetterGridConfig): Record<string, unknown> => ({ ...g })
