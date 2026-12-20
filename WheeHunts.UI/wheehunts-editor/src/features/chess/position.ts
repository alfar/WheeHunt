import { FILES, PIECE_SVG, type PlacedPiece } from 'wheehunts-blocks'

// The board itself is drawn by the blocks package, which the phone uses too.
export { FILES, type PlacedPiece }
/** What one side starts with: the most it may hold while the limit is on (the same numbers as the server). */
export const STARTING_COUNTS: Record<string, number> = { K: 1, Q: 1, R: 2, B: 2, N: 2, P: 8 }
export const PIECE_KINDS = ['K', 'Q', 'R', 'B', 'N', 'P'] as const

/** What a `chess-diagram` block says, with anything unusable left out. */
export function readDiagram(config: Record<string, unknown>) {
  const valid = (s: unknown): s is string => typeof s === 'string' && /^[a-h][1-8]$/.test(s)
  const pieces = (Array.isArray(config.pieces) ? config.pieces : []).flatMap((p) => {
    const q = p as Partial<PlacedPiece> | null
    return q && valid(q.square) && typeof q.piece === 'string' && PIECE_SVG[q.piece] ? [{ square: q.square, piece: q.piece }] : []
  })
  const highlights = (Array.isArray(config.highlights) ? config.highlights : []).filter(valid)
  return { pieces, highlights, limit: config.limit === true, coordinates: config.coordinates !== false }
}

/** How many of each piece the position holds, keyed by piece (wK, bP, ...). */
export function countPieces(pieces: PlacedPiece[]) {
  const counts: Record<string, number> = {}
  for (const p of pieces) counts[p.piece] = (counts[p.piece] ?? 0) + 1
  return counts
}

/** Whether a position keeps to the limit of a starting set (the server refuses it otherwise). */
export function withinLimit(pieces: PlacedPiece[]) {
  const counts = countPieces(pieces)
  return Object.entries(counts).every(([piece, n]) => n <= STARTING_COUNTS[piece[1]])
    && pieces.every((p) => !(p.piece[1] === 'P' && (p.square[1] === '1' || p.square[1] === '8')))
}
