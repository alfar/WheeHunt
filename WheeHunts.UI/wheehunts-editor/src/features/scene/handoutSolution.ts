import type { SetupBlock } from '../../api/types'
import type { MessageKey } from '../../i18n/I18n'
import { plainMessage } from '../ciphers/encode'
import { readCipher, shiftedAlphabet } from '../ciphers/tables'
import { readGrid } from '../grid/model'
import { readLetterGrid } from '../letters/model'

type Translate = (key: MessageKey, params?: Record<string, string | number>) => string

/**
 * What a handout block says in plain words, for the parent's run book: the message of a code (and the alphabets of a shift), the word a
 * letter grid hides, the path through a chained coordinate grid. Null for a block with no solution, or one not filled in yet.
 */
export function handoutSolution(block: SetupBlock, t: Translate): string | null {
  const c = block.config
  if (block.type === 'cipher') {
    const cipher = readCipher(c)
    const message = plainMessage(cipher)
    if (!message) return null
    const lines = [`${t('handout.solution.cipher', { cipher: t(`cipher.type.${cipher.cipher}` as MessageKey) })}: ${message}`]
    if (cipher.cipher === 'shift') {
      lines.push(cipher.alphabet.toUpperCase(), shiftedAlphabet(cipher.alphabet, cipher.keyword, cipher.shift).toUpperCase())
    }
    return lines.join('\n')
  }
  if (block.type === 'letter-grid') {
    const word = readLetterGrid(c).word
    return word ? `${t('handout.solution.word')}: ${word}` : null
  }
  if (block.type === 'coordinate-grid') {
    const { chain } = readGrid(c)
    return chain.length > 0 ? `${t('handout.solution.chain')}: ${chain.join(' → ')}` : null
  }
  return null
}
