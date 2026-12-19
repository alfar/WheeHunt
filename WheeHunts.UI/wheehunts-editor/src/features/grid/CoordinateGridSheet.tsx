import { useApi } from '../../api/ApiContext'
import type { MediaReference, MediaSource } from '../../api/types'
import { columnLetters, nextInChain, readGrid, squareName } from './model'

/** A picture in a square: an upload, an address or one cell of a sprite sheet. Nothing for an empty reference. */
function CellImage({ image }: { image: MediaReference }) {
  const api = useApi()
  const url = (s: MediaSource) => (s.kind === 'asset' ? (s.mediaId ? api.mediaUrl(s.mediaId, 'display') : null) : s.url || null)
  if (image.kind === 'none') return null
  if (image.kind === 'sprite') {
    const sheet = url(image.sheet)
    if (!sheet) return null
    const col = image.index % image.columns
    const row = Math.floor(image.index / image.columns)
    return (
      <div
        role="img"
        aria-label=""
        className="min-h-0 w-full flex-1"
        style={{
          backgroundImage: `url("${sheet}")`,
          backgroundSize: `${image.columns * 100}% ${image.rows * 100}%`,
          backgroundPosition: `${image.columns > 1 ? (col / (image.columns - 1)) * 100 : 0}% ${image.rows > 1 ? (row / (image.rows - 1)) * 100 : 0}%`,
          backgroundRepeat: 'no-repeat',
        }}
      />
    )
  }
  const src = url(image)
  return src ? <img src={src} alt="" className="min-h-0 w-full flex-1 object-contain" /> : null
}

/**
 * The grid as it prints: the column letters across the top, the row numbers down the side, and in each square its hint (a
 * picture, a text or both). A square on the chain also names the next square, so one hint leads to the next.
 */
export function CoordinateGridSheet({ config, className = '' }: { config: Record<string, unknown>; className?: string }) {
  const grid = readGrid(config)
  return (
    <div
      className={`grid w-full break-inside-avoid ${className}`}
      style={{ gridTemplateColumns: `5mm repeat(${grid.columns}, minmax(0, 1fr))` }}
      role="table"
      aria-label="grid"
    >
      <div />
      {columnLetters(grid.columns).map((letter) => <div key={letter} className="pb-0.5 text-center text-sm font-bold">{letter}</div>)}
      {Array.from({ length: grid.rows }, (_, row) => (
        <div key={row} className="contents">
          <div className="flex items-center justify-center pr-0.5 text-sm font-bold">{row + 1}</div>
          {Array.from({ length: grid.columns }, (_, column) => {
            const square = squareName(column, row)
            const cell = grid.cells[square]
            const next = nextInChain(grid.chain, square)
            return (
              <div key={square} role="cell" aria-label={square} className="relative flex aspect-square min-w-0 flex-col items-center overflow-hidden border border-slate-700 p-[0.6mm]">
                {cell?.image && <CellImage image={cell.image} />}
                {cell?.text && <span className="w-full text-center text-[2.4mm] leading-[1.1] break-words">{cell.text}</span>}
                {next && <span className="absolute top-0 right-0 rounded-bl bg-white px-[0.8mm] text-[2.4mm] leading-tight font-bold">→{next}</span>}
              </div>
            )
          })}
        </div>
      ))}
    </div>
  )
}
