import {
  asciiCode, brailleDigit, brailleOf, BRAILLE_NUMBER_SIGN, cistercianDigits, morseOf, shiftedAlphabet,
  type CipherConfig,
} from './tables'

/** One written sign of an encoded message. `source` is what it stands for, for the parent's solution and for screen readers. */
export type Written =
  | { kind: 'text'; source: string; text: string }
  | { kind: 'braille'; source: string; dots: string }
  | { kind: 'morse'; source: string; code: string }
  | { kind: 'pigpen'; source: string; index: number }
  | { kind: 'cistercian'; source: string; digits: [number, number, number, number] }

/** A message as lines of words of symbols. A symbol is null for a character the code cannot write (the server refuses those). */
export type Encoded = Written[][][]

const PASS_THROUGH = /^[0-9.,:;!?'-]$/

/** Writes the message in the code. Case does not matter; line breaks and spaces are kept as the gaps between words. */
export function encodeMessage(c: CipherConfig): Encoded {
  const letters = [...c.alphabet]
  const cipherAlphabet = c.cipher === 'shift' ? [...shiftedAlphabet(c.alphabet, c.keyword, c.shift)] : []

  const one = (ch: string): Written | null => {
    switch (c.cipher) {
      case 'a1z26': {
        const i = letters.indexOf(ch)
        return i < 0 ? null : { kind: 'text', source: ch, text: String(i + 1) }
      }
      case 'shift': {
        const i = letters.indexOf(ch)
        if (i >= 0) return { kind: 'text', source: ch, text: cipherAlphabet[i].toUpperCase() }
        return PASS_THROUGH.test(ch) ? { kind: 'text', source: ch, text: ch } : null
      }
      case 'ascii':
        return ch >= ' ' && ch <= '~' ? { kind: 'text', source: ch, text: asciiCode(ch, c.base) } : null
      case 'morse': {
        const code = morseOf(ch, c.table)
        return code && (letters.includes(ch) || /\d/.test(ch)) ? { kind: 'morse', source: ch, code } : null
      }
      case 'pigpen': {
        const i = letters.indexOf(ch)
        return i < 0 ? null : { kind: 'pigpen', source: ch, index: i }
      }
      default: return null
    }
  }

  return c.message.toLowerCase().split('\n').map((line) => line.split(/ +/).filter(Boolean).map((word) => {
    if (c.cipher === 'cistercian') {
      const digits = cistercianDigits(word)
      return digits ? [{ kind: 'cistercian' as const, source: word, digits }] : []
    }
    if (c.cipher === 'braille') {
      // A run of digits starts with the number sign, which is the dots 3456 on their own.
      const symbols: Written[] = []
      let inNumber = false
      for (const ch of word) {
        if (/\d/.test(ch)) {
          if (!inNumber) symbols.push({ kind: 'braille', source: '#', dots: BRAILLE_NUMBER_SIGN })
          inNumber = true
          symbols.push({ kind: 'braille', source: ch, dots: brailleDigit(ch) })
        } else {
          inNumber = false
          const dots = letters.includes(ch) ? brailleOf(ch, c.table) : undefined
          if (dots) symbols.push({ kind: 'braille', source: ch, dots })
        }
      }
      return symbols
    }
    return [...word].flatMap((ch) => one(ch) ?? [])
  }))
}

/** The parts of the message the code cannot write (characters, or numbers for Cistercian), which the server would refuse. */
export function unsupported(c: CipherConfig): string[] {
  if (c.cipher === 'cistercian') return c.message.split(/\s+/).filter((w) => w !== '' && !cistercianDigits(w))
  return [...new Set([...c.message.toLowerCase()].filter((ch) => ch !== ' ' && ch !== '\n' && encodeMessage({ ...c, message: ch }).flat(2).length === 0))]
}

/** The message the children should end up with, as plain text, for the parent's page. */
export const plainMessage = (c: CipherConfig) => c.message.trim()
