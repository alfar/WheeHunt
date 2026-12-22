import type { Block, MediaReference } from '../../api/types'
import type { MessageKey } from '../../i18n/I18n'
import { cipherConfig, newCipher } from '../ciphers/tables'
import { letterGridConfig, makeGrid } from '../letters/model'

/** One input in a block's form. The form for a block type is just a list of these (see ConfigForm). */
export type Field =
  | { kind: 'text'; name: string; label: MessageKey; multiline?: boolean; required?: boolean; maxLength?: number; showWhen?: string }
  | { kind: 'number'; name: string; label: MessageKey; min: number; max: number; required?: boolean }
  | { kind: 'select'; name: string; label: MessageKey; options: { value: string; label: MessageKey }[]; defaultValue: string }
  | { kind: 'media'; name: string; label: MessageKey; required?: boolean }
  | { kind: 'intList'; name: string; label: MessageKey; hint: MessageKey }
  | { kind: 'choiceList'; name: string; label: MessageKey; options: { value: string; label: MessageKey }[]; min: number; max: number }
  | { kind: 'colour'; name: string; label: MessageKey }
  /** A yes/no option. Unchecked leaves the config, so the server's default (off) applies. */
  | { kind: 'checkbox'; name: string; label: MessageKey; hint?: MessageKey }

/**
 * What the editor knows about one block type: how to label it, what a new one starts as, and the fields of its form.
 * The types themselves live on the server (BlockTypes in WheeHunts.Domain); a type that is not listed here is kept
 * unchanged and shown as "cannot be edited here yet". A type with a more special form could later add a `Editor`
 * component here and use it instead of the generated form.
 */
export interface BlockTypeInfo {
  type: string
  label: MessageKey
  /** Interactive blocks are the puzzles: they take attempts. The rest only show something. */
  interactive: boolean
  create: () => Record<string, unknown>
  fields: Field[]
  /** Only for containers: the named areas that hold blocks (the same names as `Areas` on the server). */
  areas?: { name: string; label: MessageKey }[]
  /** Types a container refuses to hold, such as columns inside columns. */
  cannotHold?: string[]
  /** Only for the parent's handouts: never offered among the blocks the players see. */
  setupOnly?: boolean
}

const prompt: Field = { kind: 'text', name: 'prompt', label: 'block.prompt', multiline: true, maxLength: 500 }

const wireColours: { value: string; label: MessageKey }[] = [
  { value: 'red', label: 'colour.red' },
  { value: 'blue', label: 'colour.blue' },
  { value: 'yellow', label: 'colour.yellow' },
  { value: 'green', label: 'colour.green' },
  { value: 'black', label: 'colour.black' },
  { value: 'white', label: 'colour.white' },
]

/** A new picture block starts empty: it saves, and a hunt lists it as still to do until a picture is chosen. */
const emptyUpload: MediaReference = { kind: 'none' }

export const blockTypes: BlockTypeInfo[] = [
  {
    type: 'text',
    label: 'block.type.text',
    interactive: false,
    create: () => ({ text: '', style: 'body' }),
    fields: [
      { kind: 'text', name: 'text', label: 'block.text', multiline: true, required: true, maxLength: 4000 },
      {
        kind: 'select', name: 'style', label: 'block.style', defaultValue: 'body',
        options: [
          { value: 'body', label: 'block.style.body' },
          { value: 'heading', label: 'block.style.heading' },
          { value: 'hint', label: 'block.style.hint' },
        ],
      },
    ],
  },
  {
    type: 'image',
    label: 'block.type.image',
    interactive: false,
    create: () => ({ image: emptyUpload, alt: '' }),
    fields: [
      { kind: 'media', name: 'image', label: 'block.image', required: true },
      { kind: 'text', name: 'alt', label: 'block.alt', required: true, maxLength: 300 },
      { kind: 'text', name: 'caption', label: 'block.caption', maxLength: 500 },
    ],
  },
  {
    type: 'hint-card',
    label: 'block.type.hint-card',
    interactive: false,
    create: () => ({ text: '' }),
    fields: [
      { kind: 'text', name: 'title', label: 'block.title', maxLength: 100 },
      { kind: 'text', name: 'text', label: 'block.text', multiline: true, required: true, maxLength: 2000 },
      { kind: 'media', name: 'image', label: 'block.image' },
      { kind: 'text', name: 'imageAlt', label: 'block.alt', required: true, maxLength: 300, showWhen: 'image' },
    ],
  },
  {
    type: 'morse-lamp',
    label: 'block.type.morse-lamp',
    interactive: false,
    create: () => ({ message: 'sos' }),
    fields: [
      { kind: 'text', name: 'message', label: 'block.morse.message', required: true, maxLength: 40 },
      { kind: 'number', name: 'unitMs', label: 'block.morse.unit', min: 50, max: 2000 },
      prompt,
    ],
  },
  {
    type: 'code-word',
    label: 'block.type.code-word',
    interactive: true,
    create: () => ({ answer: '' }),
    fields: [
      { kind: 'text', name: 'answer', label: 'block.answer', required: true, maxLength: 100 },
      prompt,
    ],
  },
  {
    type: 'sequence-memory',
    label: 'block.type.sequence-memory',
    interactive: true,
    create: () => ({ pads: 4, sequence: [0, 1, 2] }),
    fields: [
      { kind: 'number', name: 'pads', label: 'block.sequence.pads', min: 2, max: 9, required: true },
      { kind: 'intList', name: 'sequence', label: 'block.sequence.sequence', hint: 'block.sequence.sequence.hint' },
      { kind: 'number', name: 'startLength', label: 'block.sequence.start', min: 1, max: 30 },
      { kind: 'number', name: 'speedMs', label: 'block.sequence.speed', min: 200, max: 3000 },
      prompt,
    ],
  },
  {
    type: 'wire-cut',
    label: 'block.type.wire-cut',
    interactive: true,
    create: () => ({ wires: ['red', 'blue'], cutOrder: [0, 1] }),
    fields: [
      { kind: 'choiceList', name: 'wires', label: 'block.wire.wires', options: wireColours, min: 2, max: 8 },
      { kind: 'intList', name: 'cutOrder', label: 'block.wire.order', hint: 'block.wire.order.hint' },
      prompt,
    ],
  },
  {
    type: 'colour-match',
    label: 'block.type.colour-match',
    interactive: true,
    create: () => ({ target: '#ff0000' }),
    fields: [
      { kind: 'colour', name: 'target', label: 'block.colour.target' },
      { kind: 'number', name: 'tolerance', label: 'block.colour.tolerance', min: 0, max: 441 },
      { kind: 'checkbox', name: 'showTarget', label: 'block.colour.showTarget', hint: 'block.colour.showTarget.hint' },
      prompt,
    ],
  },
  {
    type: 'button',
    label: 'block.type.button',
    interactive: true,
    create: () => ({ label: '' }),
    fields: [
      { kind: 'text', name: 'label', label: 'block.button.label', required: true, maxLength: 60 },
      { kind: 'text', name: 'text', label: 'block.button.text', multiline: true, maxLength: 500 },
    ],
  },
  {
    type: 'box',
    label: 'block.type.box',
    interactive: false,
    create: () => ({ style: 'plain' }),
    areas: [{ name: 'default', label: 'block.area.default' }, { name: 'output', label: 'block.area.output' }],
    fields: [
      { kind: 'text', name: 'title', label: 'block.title', maxLength: 100 },
      {
        kind: 'select', name: 'style', label: 'block.style', defaultValue: 'plain',
        options: [
          { value: 'plain', label: 'block.style.plain' },
          { value: 'card', label: 'block.style.card' },
          { value: 'machine', label: 'block.style.machine' },
          { value: 'cut', label: 'block.style.cut' },
        ],
      },
    ],
  },
  {
    type: 'columns',
    label: 'block.type.columns',
    interactive: false,
    create: () => ({}),
    areas: [{ name: 'left', label: 'block.area.left' }, { name: 'right', label: 'block.area.right' }],
    cannotHold: ['columns'],
    fields: [],
  },
  { type: 'divider', label: 'block.type.divider', interactive: false, create: () => ({}), fields: [] },
  // The status blocks have no settings: they show the game for the phone that looks at them.
  { type: 'current-character', label: 'block.type.current-character', interactive: false, create: () => ({}), fields: [] },
  { type: 'character-picker', label: 'block.type.character-picker', interactive: false, create: () => ({}), fields: [] },
  { type: 'inventory', label: 'block.type.inventory', interactive: false, create: () => ({}), fields: [] },
  { type: 'room-items', label: 'block.type.room-items', interactive: false, create: () => ({}), fields: [] },
  // A handout: one page for the children. Its blocks go one under the other, and two handouts never share a page. No settings, no title.
  { type: 'handout', label: 'block.type.handout', interactive: false, setupOnly: true, create: () => ({}), areas: [{ name: 'default', label: 'block.area.default' }], fields: [] },
  // A handout: the QR code of one scene cut into pieces, of which this block hands out some. The scene is chosen in the form.
  { type: 'qr-pieces', label: 'block.type.qr-pieces', interactive: false, setupOnly: true, create: () => ({ scene: '', pieces: 4, parts: [] }), fields: [] },
  // An 8 x 8 chess board with pieces and highlighted squares: a handout, and a hint in a virtual scene. Its form is its own (see ChessDiagramForm).
  { type: 'chess-diagram', label: 'block.type.chess-diagram', interactive: false, create: () => ({ pieces: [], highlights: [], limit: false, coordinates: true }), fields: [] },
  // A message in a code (braille, A1Z26, shift, ASCII, pigpen, Cistercian, Morse) and its key chart: a handout, and in a virtual scene the
  // message as a hint (the phone is sent only the written signs, never the key chart). Its form is its own (see CipherForm).
  { type: 'cipher', label: 'block.type.cipher', interactive: false, create: () => cipherConfig(newCipher('da')), fields: [] },
  // A handout: a grid of hints addressed like battleship squares (D3), optionally chained. Its form is its own (see CoordinateGridForm).
  { type: 'coordinate-grid', label: 'block.type.coordinate-grid', interactive: false, setupOnly: true, create: () => ({ columns: 8, rows: 8, cells: {}, chain: [] }), fields: [] },
  // A handout: a grid of letters with a word in it, and a mask that shows the word. Its form is its own (see LetterGridForm).
  { type: 'letter-grid', label: 'block.type.letter-grid', interactive: false, setupOnly: true, create: () => letterGridConfig(makeGrid('', 6, 6, 'cutout', 'da')), fields: [] },
  // A handout: one entry of a manual for a wire-cut puzzle, with the same wires and cut order. The author hands out several, one matching the puzzle.
  {
    type: 'wire-manual',
    label: 'block.type.wire-manual',
    interactive: false,
    setupOnly: true,
    create: () => ({ wires: ['red', 'blue'], cutOrder: [0, 1] }),
    fields: [
      { kind: 'choiceList', name: 'wires', label: 'block.wire.wires', options: wireColours, min: 2, max: 8 },
      { kind: 'intList', name: 'cutOrder', label: 'block.wire.order', hint: 'block.wire.order.hint' },
    ],
  },
]

export const findBlockType = (type: string): BlockTypeInfo | undefined => blockTypes.find((b) => b.type === type)

/** The types the players can be shown. */
export const playerBlockTypes = blockTypes.filter((b) => !b.setupOnly).map((b) => b.type)

/** The types a parent's setup documents can hold (the server allows only these). */
export const setupBlockTypes = ['text', 'image', 'columns', 'box', 'handout', 'qr-pieces', 'chess-diagram', 'cipher', 'coordinate-grid', 'letter-grid', 'wire-manual']

/** The setup section a type may only be used in (none: any), as the server says. */
export const handoutOnlyTypes = ['columns', 'box', 'handout', 'qr-pieces', 'chess-diagram', 'cipher', 'coordinate-grid', 'letter-grid', 'wire-manual']

/** A new block of a type. Block ids are unique across the plan and only use letters, digits, "-" and "_". */
export const newBlock = (type: string): Block => ({
  id: `${type}-${crypto.randomUUID().slice(0, 8)}`,
  type,
  config: findBlockType(type)?.create() ?? {},
})
