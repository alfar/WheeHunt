import { renderToStaticMarkup } from 'react-dom/server'
import { QRCodeSVG } from 'qrcode.react'

// QR codes for paper. Sizes are in millimetres (CSS `mm`), so a printed code is the size we say it is.

export type QrLevel = 'L' | 'M' | 'Q' | 'H'

/** The white border every QR needs around it, in modules. The standard asks for four. */
export const QUIET_ZONE = 4

/**
 * How many modules a QR for this text has per side, quiet zone included. The generator does not expose
 * it, so we read it from the SVG it draws. `boostLevel` is off so the error correction is the one asked for.
 */
export function qrModules(value: string, level: QrLevel): number {
  const svg = renderToStaticMarkup(<QRCodeSVG value={value} level={level} marginSize={QUIET_ZONE} boostLevel={false} />)
  const match = /viewBox="0 0 (\d+) \d+"/.exec(svg)
  if (!match) throw new Error('Could not read the size of the QR code')
  return Number(match[1])
}

/** A whole QR code, `mm` wide, black on white, with its quiet zone. */
export function QrSvg({ value, level = 'M', mm, title }: { value: string; level?: QrLevel; mm: number; title?: string }) {
  return (
    <QRCodeSVG
      value={value}
      level={level}
      marginSize={QUIET_ZONE}
      boostLevel={false}
      size={mm}
      title={title}
      style={{ width: `${mm}mm`, height: `${mm}mm` }}
    />
  )
}

/** One rectangle of a QR code, in modules: where it starts and how big it is. */
export interface Span {
  start: number
  size: number
}

/** Splits `total` modules into `parts` runs that differ in size by at most one module. */
export function splitSpans(total: number, parts: number): Span[] {
  const base = Math.floor(total / parts)
  const extra = total % parts
  const spans: Span[] = []
  let start = 0
  for (let i = 0; i < parts; i++) {
    const size = base + (i < extra ? 1 : 0)
    spans.push({ start, size })
    start += size
  }
  return spans
}

/** How many pieces a fragment sheet can have, as [columns, rows]. */
export const PIECE_GRIDS = { 4: [2, 2], 6: [3, 2], 9: [3, 3] } as const satisfies Record<number, readonly [number, number]>
export type PieceCount = keyof typeof PIECE_GRIDS
export const PIECE_COUNTS = Object.keys(PIECE_GRIDS).map(Number) as PieceCount[]

export interface Piece {
  /** 1-based, row by row from the top left: the number the parent's map uses. */
  number: number
  row: number
  column: number
  x: Span
  y: Span
}

/** Cuts a QR code of `modules` per side into a grid of pieces. */
export function cutIntoPieces(modules: number, count: PieceCount): Piece[] {
  const [columns, rows] = PIECE_GRIDS[count]
  const xs = splitSpans(modules, columns)
  const ys = splitSpans(modules, rows)
  return ys.flatMap((y, row) => xs.map((x, column) => ({ number: row * columns + column + 1, row: row + 1, column: column + 1, x, y })))
}

/**
 * One piece of a QR code, cut at module borders. The whole code is drawn inside an SVG that only shows the
 * piece's rectangle, so what you see is exactly that part of the code. `mmPerModule` fixes the print size.
 */
export function QrPiece({ value, level, modules, piece, mmPerModule }: {
  value: string; level: QrLevel; modules: number; piece: Piece; mmPerModule: number
}) {
  const { x, y } = piece
  return (
    <svg
      viewBox={`${x.start} ${y.start} ${x.size} ${y.size}`}
      style={{ width: `${x.size * mmPerModule}mm`, height: `${y.size * mmPerModule}mm`, display: 'block' }}
      shapeRendering="crispEdges"
      role="img"
      aria-label={String(piece.number)}
    >
      <QRCodeSVG value={value} level={level} marginSize={QUIET_ZONE} boostLevel={false} size={modules} x={0} y={0} />
    </svg>
  )
}

/** A deterministic shuffle, so a sheet looks the same every time it is opened but the pieces are not in order. */
export function shuffled<T>(items: readonly T[], seed: string): T[] {
  let h = 2166136261
  for (const ch of seed) h = Math.imul(h ^ ch.charCodeAt(0), 16777619)
  const random = () => {
    h = (h + 0x6d2b79f5) | 0
    let t = Math.imul(h ^ (h >>> 15), 1 | h)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
  const copy = [...items]
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1))
    ;[copy[i], copy[j]] = [copy[j], copy[i]]
  }
  return copy
}
