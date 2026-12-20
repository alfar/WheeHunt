import { useId } from 'react'
import { PIECE_SVG } from './pieceSvg'

export interface PlacedPiece { square: string; piece: string }

export const FILES = 'abcdefgh'

const SQUARE = 45
const MARGIN = 16

/**
 * An 8 x 8 board, white at the bottom, drawn as SVG so it prints sharp at any size. Highlighted squares are hatched, so
 * they still show on a black-and-white printer. Give `onSquare` to make the squares clickable (the editor).
 */
export function ChessBoard({ pieces, highlights, coordinates = true, onSquare, label, className }: {
  pieces: PlacedPiece[]
  highlights: string[]
  coordinates?: boolean
  onSquare?: (square: string) => void
  label?: string
  className?: string
}) {
  const hatch = useId()
  const margin = coordinates ? MARGIN : 0
  const size = SQUARE * 8 + margin * 2
  const at = (square: string) => ({ x: margin + FILES.indexOf(square[0]) * SQUARE, y: margin + (8 - Number(square[1])) * SQUARE })
  const squares = FILES.split('').flatMap((f) => [1, 2, 3, 4, 5, 6, 7, 8].map((r) => `${f}${r}`))

  return (
    <svg viewBox={`0 0 ${size} ${size}`} role="img" aria-label={label} className={className}>
      <defs>
        <pattern id={hatch} width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
          <rect width="6" height="6" fill="#fff" fillOpacity="0.55" />
          <rect width="2.5" height="6" fill="#000" fillOpacity="0.5" />
        </pattern>
      </defs>
      {squares.map((s) => {
        const { x, y } = at(s)
        const dark = (FILES.indexOf(s[0]) + Number(s[1])) % 2 === 1
        return (
          <g key={s} onClick={onSquare ? () => onSquare(s) : undefined} className={onSquare ? 'cursor-pointer' : undefined} data-square={s}>
            <rect x={x} y={y} width={SQUARE} height={SQUARE} fill={dark ? '#cbd5e1' : '#fff'} />
            {highlights.includes(s) && <rect x={x} y={y} width={SQUARE} height={SQUARE} fill={`url(#${hatch})`} />}
          </g>
        )
      })}
      <rect x={margin} y={margin} width={SQUARE * 8} height={SQUARE * 8} fill="none" stroke="#000" strokeWidth="1.5" pointerEvents="none" />
      {highlights.map((s) => {
        const { x, y } = at(s)
        return <rect key={`h${s}`} x={x + 1.5} y={y + 1.5} width={SQUARE - 3} height={SQUARE - 3} fill="none" stroke="#000" strokeWidth="2.5" pointerEvents="none" />
      })}
      {pieces.map((p) => {
        const { x, y } = at(p.square)
        return <g key={p.square} transform={`translate(${x} ${y})`} pointerEvents="none" dangerouslySetInnerHTML={{ __html: PIECE_SVG[p.piece] }} />
      })}
      {coordinates && FILES.split('').map((f, i) => (
        <g key={f} fontSize="11" fontFamily="sans-serif" textAnchor="middle" fill="#000">
          <text x={margin + i * SQUARE + SQUARE / 2} y={margin - 4}>{f}</text>
          <text x={margin + i * SQUARE + SQUARE / 2} y={size - 4}>{f}</text>
        </g>
      ))}
      {coordinates && [1, 2, 3, 4, 5, 6, 7, 8].map((r) => (
        <g key={r} fontSize="11" fontFamily="sans-serif" textAnchor="middle" fill="#000">
          <text x={margin / 2} y={margin + (8 - r) * SQUARE + SQUARE / 2 + 4}>{r}</text>
          <text x={size - margin / 2} y={margin + (8 - r) * SQUARE + SQUARE / 2 + 4}>{r}</text>
        </g>
      ))}
    </svg>
  )
}
