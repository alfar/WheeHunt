import type { Block, Hunt, Scene } from '../../api/types'
import type { Translate } from '../../i18n/I18n'
import { shuffled } from './qr'

// What the printed documents are built from. Everything here is derived from the plan and the hunt, never
// authored separately (design document, section 7.4). Pure functions, so they are easy to test.

/**
 * The scenes in the order the game is played: from the start scene along the connections, breadth first.
 * Scenes that cannot be reached from the start follow in the order they were made.
 */
export function gameOrder(plan: Pick<Hunt, 'scenes' | 'connections' | 'startSceneId'>): Scene[] {
  const byId = new Map(plan.scenes.map((s) => [s.id, s]))
  const seen = new Set<string>()
  const ordered: Scene[] = []
  const queue = plan.startSceneId ? [plan.startSceneId] : []

  while (queue.length > 0) {
    const id = queue.shift()!
    const scene = byId.get(id)
    if (!scene || seen.has(id)) continue
    seen.add(id)
    ordered.push(scene)
    for (const c of plan.connections) if (c.fromSceneId === id) queue.push(c.toSceneId)
  }

  return [...ordered, ...plan.scenes.filter((s) => !seen.has(s.id))]
}

/** The card (QR token and typed code) of a scene, if the hunt has one. */
export function cardOf(hunt: Hunt, sceneId: string) {
  return hunt.entryPoints.find((e) => e.sceneId === sceneId)
}

/** The code as printed: ABCD-EFGH. */
export const formatCode = (code: string) => (code.length === 8 ? `${code.slice(0, 4)}-${code.slice(4)}` : code)

/** The address a card's QR opens: `<player>/?c=<token>`. Null while the player address is not a valid URL. */
export function cardLink(playerUrl: string, token: string): string | null {
  try {
    const url = new URL(playerUrl.trim())
    url.searchParams.set('c', token)
    return url.toString()
  } catch {
    return null
  }
}

const text = (value: unknown): string => (typeof value === 'string' ? value : '')
const list = (value: unknown): unknown[] => (Array.isArray(value) ? value : [])

/** What the players see of a block, as a line of text for the run book. Null when there is nothing to say. */
export function kidsSee(block: Block): string | null {
  const c = block.config
  switch (block.type) {
    case 'text':
      return text(c.text) || null
    case 'hint-card':
      return [text(c.title), text(c.text)].filter(Boolean).join(': ') || null
    case 'image':
      return text(c.alt) || text(c.caption) || null
    default:
      return text(c.prompt) || null
  }
}

/** The answer to an interactive or display puzzle, labelled, for the parent. Null for blocks without one. */
export function solutionOf(block: Block, t: Translate): { label: string; value: string } | null {
  const c = block.config
  switch (block.type) {
    case 'code-word':
      return { label: t('print.solution.word'), value: text(c.answer) }
    case 'morse-lamp':
      return { label: t('print.solution.message'), value: text(c.message) }
    case 'sequence-memory':
      return {
        label: t('print.solution.sequence', { pads: Number(c.pads) || 0 }),
        value: list(c.sequence).map((p) => Number(p) + 1).join(' - '),
      }
    case 'wire-cut': {
      const wires = list(c.wires).map(text)
      return { label: t('print.solution.wires'), value: list(c.cutOrder).map((i) => colourName(wires[Number(i)], t)).join(', ') }
    }
    case 'colour-match':
      return { label: t('print.solution.colour'), value: text(c.target) }
    default:
      return null
  }
}

const COLOURS = ['red', 'blue', 'yellow', 'green', 'black', 'white'] as const
type Colour = (typeof COLOURS)[number]

const colourName = (colour: string | undefined, t: Translate) =>
  colour && (COLOURS as readonly string[]).includes(colour) ? t(`colour.${colour as Colour}.plural`) : (colour ?? '')

const capitalise = (s: string) => (s ? s[0].toUpperCase() + s.slice(1) : s)

/**
 * The printed manual for a `wire-cut` puzzle, generated from its solution so the two can never disagree
 * (design document, section 5). It is a list of rules that together fix the order, in a shuffled order so
 * reading from the top does not give the answer away. Returns null if the config is not usable.
 */
export function wireManual(block: Block, t: Translate): string[] | null {
  const wires = list(block.config.wires).map(text)
  const order = list(block.config.cutOrder).map(Number)
  if (wires.length === 0 || order.length === 0 || order.some((i) => !Number.isInteger(i) || i < 0 || i >= wires.length)) return null

  // Two wires of one colour are told apart by their place from the left.
  const describe = (index: number) => {
    const colour = wires[index]
    const same = wires.flatMap((w, i) => (w === colour ? [i] : []))
    const name = colourName(colour, t)
    return same.length > 1 ? t('print.wire.nth', { colour: name, n: same.indexOf(index) + 1 }) : t('print.wire.name', { colour: name })
  }

  const rules = order.map((wire, i) =>
    i === 0 ? t('print.wire.first', { a: describe(wire) }) : capitalise(t('print.wire.then', { a: describe(order[i - 1]), b: describe(wire) })),
  )
  const never = wires.flatMap((_, i) => (order.includes(i) ? [] : [t('print.wire.never', { a: describe(i) })]))
  return shuffled([...rules, ...never], block.id)
}

/** The Morse code for letters (with the Danish ones) and digits. Kept in step with the server's `MorseLamp`. */
export const MORSE: readonly (readonly [string, string])[] = [
  ['A', '.-'], ['B', '-...'], ['C', '-.-.'], ['D', '-..'], ['E', '.'], ['F', '..-.'], ['G', '--.'], ['H', '....'],
  ['I', '..'], ['J', '.---'], ['K', '-.-'], ['L', '.-..'], ['M', '--'], ['N', '-.'], ['O', '---'], ['P', '.--.'],
  ['Q', '--.-'], ['R', '.-.'], ['S', '...'], ['T', '-'], ['U', '..-'], ['V', '...-'], ['W', '.--'], ['X', '-..-'],
  ['Y', '-.--'], ['Z', '--..'], ['Æ', '.-.-'], ['Ø', '---.'], ['Å', '.--.-'],
  ['0', '-----'], ['1', '.----'], ['2', '..---'], ['3', '...--'], ['4', '....-'],
  ['5', '.....'], ['6', '-....'], ['7', '--...'], ['8', '---..'], ['9', '----.'],
]

/**
 * The sheets the children need: the ones generated from the plan (a manual per `wire-cut`, one Morse table) and the
 * handouts the author wrote, which are the `handout` setup blocks of each scene (one sheet per scene, in game order).
 */
export function companionsOf(plan: Pick<Hunt, 'scenes'>, order: Scene[] = plan.scenes) {
  const wireCuts = order.flatMap((scene) => scene.blocks.filter((b) => b.type === 'wire-cut').map((block) => ({ scene, block })))
  const morse = order.some((scene) => scene.blocks.some((b) => b.type === 'morse-lamp'))
  const handouts = order.flatMap((scene) => {
    const blocks = scene.setupBlocks.filter((b) => b.section === 'handout')
    return blocks.length > 0 ? [{ scene, blocks }] : []
  })
  return { wireCuts, morse, handouts }
}
