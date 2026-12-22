import type { BlockView, ItemStack } from 'wheehunts-blocks'
import type { Block, MediaReference, MediaSource } from '../../api/types'
import type { PlanRefs } from '../rules/refs'
import { encodeMessage } from '../ciphers/encode'
import { readCipher } from '../ciphers/tables'
import { readDiagram } from '../chess/position'
import { findBlockType } from './blockTypes'

/**
 * What the editor's scene preview needs to turn a block into what a phone would draw. The real thing happens on the
 * server (each block type's `View` in WheeHunts.Domain, then the Api layer resolves images); this is the same
 * mapping done on the draft, so the author sees a block before saving it. Keep it in step with the server.
 */
export interface PreviewContext {
  /** The address of an uploaded image. */
  mediaUrl: (mediaId: string) => string
  /** Roles and items of the plan, to give the status blocks (who you are, what you carry) something to show. */
  refs: PlanRefs
  /** A name for a role the plan does not have, when a block needs more roles than the plan has. */
  sampleRole: (n: number) => string
}

const str = (v: unknown): string | null => (typeof v === 'string' ? v : null)

const num = (v: unknown, fallback: number): number => (typeof v === 'number' && Number.isFinite(v) ? v : fallback)

// The same table as the server's MorseLamp (DisplayBlocks.cs).
const morse: Record<string, string> = {
  a: '.-', b: '-...', c: '-.-.', d: '-..', e: '.', f: '..-.', g: '--.', h: '....', i: '..', j: '.---', k: '-.-', l: '.-..',
  m: '--', n: '-.', o: '---', p: '.--.', q: '--.-', r: '.-.', s: '...', t: '-', u: '..-', v: '...-', w: '.--', x: '-..-',
  y: '-.--', z: '--..', æ: '.-.-', ø: '---.', å: '.--.-',
  0: '-----', 1: '.----', 2: '..---', 3: '...--', 4: '....-', 5: '.....', 6: '-....', 7: '--...', 8: '---..', 9: '----.',
}

/** Blink lengths in units, alternating on and off from "on": dot 1, dash 3, gap in a letter 1, between letters 3, between words 7. */
export function morseUnits(message: string): number[] {
  const units: number[] = []
  const words = message.toLowerCase().split(' ').filter((w) => w !== '')
  words.forEach((word, w) => {
    if (w > 0) units.push(7)
    const letters = [...word].filter((c) => morse[c])
    letters.forEach((letter, l) => {
      if (l > 0) units.push(3)
      ;[...morse[letter]].forEach((symbol, s) => {
        if (s > 0) units.push(1)
        units.push(symbol === '.' ? 1 : 3)
      })
    })
  })
  return units
}

/** The resolved picture of a reference, as the player view carries it: an address, plus a cell for a sprite. Null for an empty picture. */
export function imageView(ref: unknown, mediaUrl: (id: string) => string): { url: string; sprite?: { columns: number; rows: number; index: number } } | null {
  if (!ref || typeof ref !== 'object') return null
  const r = ref as MediaReference
  const source = (s: MediaSource) => (s.kind === 'asset' ? (s.mediaId ? mediaUrl(s.mediaId) : null) : s.url || null)
  if (r.kind === 'sprite') {
    const url = source(r.sheet)
    return url ? { url, sprite: { columns: r.columns, rows: r.rows, index: r.index } } : null
  }
  if (r.kind === 'asset' || r.kind === 'url') {
    const url = source(r)
    return url ? { url } : null
  }
  return null
}

/**
 * Stands in for a picture the player would not see yet: an empty picture, or an upload not chosen yet.
 * Without it the block draws nothing in the preview, and there is nothing to click. Only the preview uses it.
 */
const placeholder = {
  url: `data:image/svg+xml,${encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" width="600" height="300" viewBox="0 0 600 300">'
    + '<rect x="2" y="2" width="596" height="296" rx="12" fill="#f1f5f9" stroke="#94a3b8" stroke-width="3" stroke-dasharray="14 10"/>'
    + '<circle cx="410" cy="105" r="28" fill="#cbd5e1"/>'
    + '<path d="M150 235 L260 120 L335 195 L385 150 L470 235 Z" fill="#cbd5e1"/>'
    + '</svg>',
  )}`,
}

const pixels = new Map<string, string>()

/** A one-pixel PNG of a colour as a data URI, like the one the server sends for "show the target". Null for an invalid colour. */
function pixelPng(hex: string): string | null {
  if (!/^#[0-9a-f]{6}$/i.test(hex)) return null
  const known = pixels.get(hex)
  if (known) return known
  const canvas = document.createElement('canvas')
  canvas.width = 1
  canvas.height = 1
  const context = canvas.getContext('2d')
  if (!context) return null
  context.fillStyle = hex
  context.fillRect(0, 0, 1, 1)
  const uri = canvas.toDataURL('image/png')
  pixels.set(hex, uri)
  return uri
}

const item = (id: string, name: string): ItemStack => ({ item: id, count: 1, name, description: null, icon: null })

/** What a block looks like to a phone, drawn from its draft config. Every area of a container is drawn, whatever its "show only when". */
export function toBlockView(block: Block, ctx: PreviewContext): BlockView {
  const c = block.config
  const info = findBlockType(block.type)
  const view = (content: Record<string, unknown>): BlockView => ({
    id: block.id,
    type: block.type,
    interactive: info?.interactive ?? false,
    solved: false,
    content,
  })
  // The picture of a reference, or the placeholder when the author set one that does not resolve yet. No reference, no picture.
  const picture = (ref: unknown) => (ref ? (imageView(ref, ctx.mediaUrl) ?? placeholder) : null)
  const area = (name: string) => (block.children?.[name] ?? []).map((child) => toBlockView(child, ctx))

  switch (block.type) {
    case 'text':
      return view({ text: str(c.text) ?? '', style: str(c.style) ?? 'body' })
    case 'image':
      return view({ image: picture(c.image), alt: str(c.alt) ?? '', caption: str(c.caption) })
    case 'hint-card':
      return view({ title: str(c.title), text: str(c.text) ?? '', image: picture(c.image), imageAlt: str(c.imageAlt) })
    case 'morse-lamp':
      return view({ prompt: str(c.prompt), unitMs: num(c.unitMs, 300), units: morseUnits(str(c.message) ?? '') })
    case 'code-word':
      return view({ prompt: str(c.prompt) })
    case 'sequence-memory': {
      const sequence = Array.isArray(c.sequence) ? (c.sequence as number[]) : []
      const round = Math.max(1, Math.min(num(c.startLength, 1), sequence.length))
      return view({ prompt: str(c.prompt), pads: num(c.pads, 4), speedMs: num(c.speedMs, 600), round, rounds: sequence.length, show: sequence.slice(0, round) })
    }
    case 'wire-cut':
      return view({ prompt: str(c.prompt), wires: Array.isArray(c.wires) ? c.wires : [], cut: [] })
    case 'colour-match':
      return view({ prompt: str(c.prompt), ...(c.showTarget === true && str(c.target) ? { targetImage: pixelPng(str(c.target)!) } : {}) })
    case 'button':
      return view({ label: str(c.label) ?? '', text: str(c.text) })
    case 'drag-match': {
      // Areas are turned against the pieces by one place, as the server does (it turns them by a secret amount).
      const pairs = Array.isArray(c.pairs) ? (c.pairs as { image?: unknown; alt?: unknown; target?: unknown }[]) : []
      const pieces = pairs.map((p, id) => ({ id, image: picture(p.image), alt: str(p.alt) ?? '' }))
      const targets = pairs.map((_, id) => {
        const piece = (id + pairs.length - 1) % pairs.length
        return { id, image: picture(pairs[piece].target ?? pairs[piece].image), piece: null }
      })
      return view({ prompt: str(c.prompt), pieces, targets })
    }
    case 'backdrop': {
      // The same defaults as the server: all four sides always, a padding of 16 when none is given, no slice for a draft.
      const sides = (value: unknown, whenAbsent: number) => {
        const given = typeof value === 'object' && value !== null ? (value as Record<string, unknown>) : null
        return Object.fromEntries(['top', 'right', 'bottom', 'left'].map((side) => [side, !given ? whenAbsent : typeof given[side] === 'number' ? given[side] : 0]))
      }
      return {
        ...view({
          image: picture(c.image), mode: str(c.mode) ?? 'cover',
          slice: c.slice ? sides(c.slice, 0) : null, padding: sides(c.padding, 16), margin: sides(c.margin, 0),
        }),
        children: { default: area('default') },
      }
    }
    case 'box':
      return { ...view({ title: str(c.title), style: str(c.style) ?? 'plain' }), children: { default: area('default'), output: area('output') } }
    case 'columns':
      return { ...view({}), children: { left: area('left'), right: area('right') } }
    case 'chess-diagram': {
      const { pieces, highlights, coordinates } = readDiagram(c)
      return view({ pieces, highlights, coordinates })
    }
    case 'cipher': {
      // Only the written signs, as the server sends them: what each stands for is left out.
      const cipher = readCipher(c)
      const lines = cipher.showMessage ? encodeMessage(cipher).map((line) => line.map((word) => word.map(({ source: _source, ...sign }) => sign))) : []
      return view({ cipher: cipher.cipher, style: cipher.style, lines })
    }
    case 'current-character': {
      const role = ctx.refs.roles[0]
      return view({ character: { id: role?.id ?? 'sample-1', name: role?.name ?? ctx.sampleRole(1) } })
    }
    case 'character-picker': {
      const roles = ctx.refs.roles.slice(0, 3)
      const characters = [...roles]
      while (characters.length < 2) characters.push({ id: `sample-${characters.length + 1}`, name: ctx.sampleRole(characters.length + 1) })
      return view({ currentId: characters[0].id, characters })
    }
    case 'inventory':
      return view({ items: ctx.refs.items.slice(0, 2).map((i) => item(i.id, i.name)) })
    case 'room-items':
      return view({ items: ctx.refs.items.slice(2, 4).map((i) => item(i.id, i.name)) })
    default:
      return view(c)
  }
}
