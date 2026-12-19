// The codes of the `cipher` handout block and their standard tables. The server only checks that a config can be
// drawn (CipherHandout.cs); everything here is how it is drawn. Keep the allowed characters in step with the server.

export const CIPHERS = ['braille', 'a1z26', 'shift', 'ascii', 'pigpen', 'cistercian', 'morse'] as const
export type CipherKind = (typeof CIPHERS)[number]
export type AsciiBase = 'decimal' | 'hex' | 'binary'
export type PigpenStyle = 'grid' | 'crosses'

export interface CipherConfig {
  cipher: CipherKind
  message: string
  showMessage: boolean
  showKey: boolean
  /** The letters in order: the numbering of A1Z26, the rows of the shift, the order of the pigpen cells, the letters of the charts. */
  alphabet: string
  keyword: string
  shift: number
  base: AsciiBase
  style: PigpenStyle
  /** Braille dots (such as "125") or Morse codes (such as ".-") that replace the standard ones. */
  table: Record<string, string>
}

const LATIN = 'abcdefghijklmnopqrstuvwxyz'
const DANISH_ENDING = 'æøå'

/** The letters a new block starts with, for the language of the hunt and the code. */
export function defaultAlphabet(cipher: CipherKind, language: string, style: PigpenStyle = defaultStyle(language)): string {
  if (language !== 'da') return LATIN
  switch (cipher) {
    // Danish A1Z26 and the shift cipher have no w and end with æ, ø, å.
    case 'a1z26':
    case 'shift': return LATIN.replace('w', '') + DANISH_ENDING
    // The Danish frimurerkode leaves out q and w (three grids of nine); the international pigpen keeps all 26.
    case 'pigpen': return style === 'grid' ? LATIN.replace(/[qw]/g, '') + DANISH_ENDING : LATIN
    default: return LATIN + DANISH_ENDING
  }
}

export const defaultStyle = (language: string): PigpenStyle => (language === 'da' ? 'grid' : 'crosses')

export function newCipher(language: string): CipherConfig {
  return {
    cipher: 'a1z26', message: '', showMessage: true, showKey: true,
    alphabet: defaultAlphabet('a1z26', language), keyword: '', shift: 0, base: 'decimal', style: defaultStyle(language), table: {},
  }
}

/** What a `cipher` block says, with anything unusable replaced by a default. */
export function readCipher(config: Record<string, unknown>): CipherConfig {
  const s = (v: unknown, fallback = '') => (typeof v === 'string' ? v : fallback)
  const cipher = (CIPHERS as readonly string[]).includes(s(config.cipher)) ? (config.cipher as CipherKind) : 'a1z26'
  const table: Record<string, string> = {}
  if (config.table && typeof config.table === 'object') {
    for (const [k, v] of Object.entries(config.table)) if (typeof v === 'string') table[k] = v
  }
  const alphabet = [...new Set(s(config.alphabet).toLowerCase())].join('')
  return {
    cipher,
    message: s(config.message),
    showMessage: config.showMessage !== false,
    showKey: config.showKey !== false,
    alphabet,
    keyword: s(config.keyword).toLowerCase(),
    shift: typeof config.shift === 'number' && Number.isInteger(config.shift) && config.shift >= 0 ? config.shift : 0,
    base: ['decimal', 'hex', 'binary'].includes(s(config.base)) ? (config.base as AsciiBase) : 'decimal',
    style: config.style === 'crosses' ? 'crosses' : 'grid',
    table,
  }
}

/** The config as it is stored: only what the cipher uses, so a block does not keep settings of a code it left. */
export function cipherConfig(c: CipherConfig): Record<string, unknown> {
  const config: Record<string, unknown> = {
    cipher: c.cipher, message: c.message, showMessage: c.showMessage, showKey: c.showKey, alphabet: c.alphabet,
  }
  if (c.cipher === 'shift') Object.assign(config, { keyword: c.keyword, shift: c.shift })
  if (c.cipher === 'ascii') config.base = c.base
  if (c.cipher === 'pigpen') config.style = c.style
  if ((c.cipher === 'braille' || c.cipher === 'morse') && Object.keys(c.table).length > 0) config.table = c.table
  return config
}

// ---- Morse ----

export const MORSE_STANDARD: Record<string, string> = {
  a: '.-', b: '-...', c: '-.-.', d: '-..', e: '.', f: '..-.', g: '--.', h: '....', i: '..', j: '.---', k: '-.-', l: '.-..',
  m: '--', n: '-.', o: '---', p: '.--.', q: '--.-', r: '.-.', s: '...', t: '-', u: '..-', v: '...-', w: '.--', x: '-..-',
  y: '-.--', z: '--..', æ: '.-.-', ø: '---.', å: '.--.-',
  0: '-----', 1: '.----', 2: '..---', 3: '...--', 4: '....-', 5: '.....', 6: '-....', 7: '--...', 8: '---..', 9: '----.',
}

/** Signs the Morse chart lists besides letters and digits. Only the chart uses them: a message cannot (yet). */
export const MORSE_SIGNS: [string, string][] = [
  ['.', '.-.-.-'], [',', '--..--'], ['?', '..--..'], ["'", '.----.'], ['!', '-.-.--'], ['/', '-..-.'],
  ['(', '-.--.'], [')', '-.--.-'], ['&', '.-...'], [':', '---...'],
]

/** The Danish chart also has "ch" (four dashes); it is in the chart and the tree, not in a message. */
export const MORSE_CH = ['ch', '----'] as const

export const DIGITS = '0123456789'

/** The Morse code of a character, with the author's replacements applied. */
export const morseOf = (c: string, table: Record<string, string>) => table[c] ?? MORSE_STANDARD[c]

// ---- Braille ----

/** Dot numbers 1 to 6 (1, 2, 3 down the left, 4, 5, 6 down the right). æ, ø and å are the Danish ones. */
export const BRAILLE_STANDARD: Record<string, string> = {
  a: '1', b: '12', c: '14', d: '145', e: '15', f: '124', g: '1245', h: '125', i: '24', j: '245', k: '13', l: '123',
  m: '134', n: '1345', o: '135', p: '1234', q: '12345', r: '1235', s: '234', t: '2345', u: '136', v: '1236', w: '2456',
  x: '1346', y: '13456', z: '1356', æ: '345', ø: '246', å: '16',
}

export const BRAILLE_NUMBER_SIGN = '3456'

export const brailleOf = (c: string, table: Record<string, string>) => table[c] ?? BRAILLE_STANDARD[c]

/** A digit is the letter a to j after the number sign. */
export const brailleDigit = (d: string) => BRAILLE_STANDARD['jabcdefghi'[Number(d)]]

// ---- The shift cipher ----

/**
 * The cipher alphabet: the keyword, then the alphabet turned `shift` places (starting at that letter) without the
 * keyword's letters. A keyword of `løbetur` with a shift of 10 over the Danish letters gives `løbeturkmnopqsvxyzæåacdfghij`.
 */
export function shiftedAlphabet(alphabet: string, keyword: string, shift: number): string {
  const letters = [...alphabet]
  const n = letters.length
  const rotated = letters.map((_, i) => letters[(i + (n === 0 ? 0 : shift % n)) % n])
  const key = [...new Set([...keyword.toLowerCase()].filter((c) => letters.includes(c)))]
  return [...key, ...rotated.filter((c) => !key.includes(c))].join('')
}

// ---- Pigpen ----

export type PigpenShape =
  | { kind: 'cell'; row: number; col: number; dots: number }
  | { kind: 'wedge'; side: 'top' | 'left' | 'right' | 'bottom'; dots: number }

/** Where a letter sits in the pigpen figure, by its place in the alphabet. */
export function pigpenShape(index: number, style: PigpenStyle): PigpenShape {
  if (style === 'crosses' && index >= 18) {
    const j = index - 18
    return { kind: 'wedge', side: (['top', 'left', 'right', 'bottom'] as const)[j % 4], dots: j >= 4 ? 1 : 0 }
  }
  return { kind: 'cell', row: Math.floor((index % 9) / 3), col: index % 3, dots: Math.floor(index / 9) }
}

/** The figures of a pigpen key: three grids, or two grids and two crosses. A figure is the indexes of its letters. */
export function pigpenFigures(letterCount: number, style: PigpenStyle) {
  const figures: { kind: 'grid' | 'cross'; dots: number; first: number; count: number }[] = []
  const grids = style === 'grid' ? 3 : 2
  for (let g = 0; g < grids; g++) if (letterCount > g * 9) figures.push({ kind: 'grid', dots: g, first: g * 9, count: Math.min(9, letterCount - g * 9) })
  if (style === 'crosses') {
    for (let x = 0; x < 2; x++) if (letterCount > 18 + x * 4) figures.push({ kind: 'cross', dots: x, first: 18 + x * 4, count: Math.min(4, letterCount - 18 - x * 4) })
  }
  return figures
}

// ---- ASCII ----

export function asciiCode(char: string, base: AsciiBase): string {
  const code = char.charCodeAt(0)
  switch (base) {
    case 'hex': return code.toString(16).toUpperCase().padStart(2, '0')
    case 'binary': return code.toString(2).padStart(8, '0')
    default: return String(code)
  }
}

/** The printable characters, for the chart. */
export const PRINTABLE = Array.from({ length: 95 }, (_, i) => String.fromCharCode(32 + i))

// ---- Cistercian ----

/** A number's digits from units to thousands, or null when it is not a Cistercian number (1 to 9999, or 0). */
export function cistercianDigits(token: string): [number, number, number, number] | null {
  if (!/^\d{1,4}$/.test(token)) return null
  const p = token.padStart(4, '0')
  return [Number(p[3]), Number(p[2]), Number(p[1]), Number(p[0])]
}
