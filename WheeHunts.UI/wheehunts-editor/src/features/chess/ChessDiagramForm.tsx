import { useState } from 'react'
import { Button } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'
import { ChessBoard } from './ChessBoard'
import { countPieces, PIECE_KINDS, readDiagram, STARTING_COUNTS, withinLimit } from './position'
import { PIECE_SVG } from './pieceSvg'

type Config = Record<string, unknown>
/** What a click on a square does: put the chosen piece there, take a piece off, or toggle the square's highlight. */
type Tool = { kind: 'piece'; piece: string } | { kind: 'erase' } | { kind: 'highlight' }

const isTool = (a: Tool, b: Tool) => a.kind === b.kind && (a.kind !== 'piece' || (b.kind === 'piece' && a.piece === b.piece))

/** The form of a `chess-diagram` handout: click a piece (or the eraser, or the highlighter), then click squares of the board. */
export function ChessDiagramForm({ config, onChange }: { config: Config; onChange: (config: Config) => void }) {
  const t = useT()
  const diagram = readDiagram(config)
  const [tool, setTool] = useState<Tool>({ kind: 'piece', piece: 'wP' })
  const counts = countPieces(diagram.pieces)
  const exhausted = (piece: string) => diagram.limit && (counts[piece] ?? 0) >= STARTING_COUNTS[piece[1]]
  const set = (next: Partial<ReturnType<typeof readDiagram>>) => onChange({ ...config, ...diagram, ...next })

  const clicked = (square: string) => {
    if (tool.kind === 'highlight') {
      set({ highlights: diagram.highlights.includes(square) ? diagram.highlights.filter((s) => s !== square) : [...diagram.highlights, square] })
      return
    }
    const others = diagram.pieces.filter((p) => p.square !== square)
    if (tool.kind === 'erase') {
      set({ pieces: others })
      return
    }
    // Putting a piece on a square that already holds it takes it off again; a pawn may not go on the first or last rank under the limit.
    if (diagram.pieces.some((p) => p.square === square && p.piece === tool.piece)) {
      set({ pieces: others })
    } else {
      const pawnOnEdge = tool.piece[1] === 'P' && (square[1] === '1' || square[1] === '8')
      const full = (countPieces(others)[tool.piece] ?? 0) >= STARTING_COUNTS[tool.piece[1]]
      if (!diagram.limit || (!pawnOnEdge && !full)) set({ pieces: [...others, { square, piece: tool.piece }] })
    }
  }

  const toolButton = (key: string, current: Tool, label: string, content: React.ReactNode, disabled = false) => (
    <button
      key={key}
      type="button"
      aria-label={label}
      title={label}
      aria-pressed={isTool(tool, current)}
      disabled={disabled}
      onClick={() => setTool(current)}
      className={`flex h-9 w-9 items-center justify-center rounded-md border text-xs ${isTool(tool, current) ? 'border-sky-600 bg-sky-50 ring-2 ring-sky-300' : 'border-slate-300 bg-white'} ${disabled ? 'opacity-30' : ''}`}
    >
      {content}
    </button>
  )

  const canLimit = withinLimit(diagram.pieces)

  return (
    <div className="flex flex-col gap-3">
      <ChessBoard
        pieces={diagram.pieces}
        highlights={diagram.highlights}
        coordinates={diagram.coordinates}
        onSquare={clicked}
        label={t('chess.board')}
        className="w-full max-w-sm"
      />
      {(['w', 'b'] as const).map((colour) => (
        <div key={colour} className="flex flex-wrap gap-1" role="group" aria-label={t(`chess.colour.${colour}`)}>
          {PIECE_KINDS.map((kind) => {
            const piece = `${colour}${kind}`
            return toolButton(
              piece,
              { kind: 'piece', piece },
              t(`chess.piece.${piece}` as MessageKey),
              <svg viewBox="0 0 45 45" className="h-7 w-7" aria-hidden dangerouslySetInnerHTML={{ __html: PIECE_SVG[piece] }} />,
              exhausted(piece),
            )
          })}
        </div>
      ))}
      <div className="flex flex-wrap items-center gap-1">
        {toolButton('highlight', { kind: 'highlight' }, t('chess.tool.highlight'), <span aria-hidden className="h-5 w-5 border-2 border-black" style={{ background: 'repeating-linear-gradient(45deg,#fff 0 3px,#888 3px 5px)' }} />)}
        {toolButton('erase', { kind: 'erase' }, t('chess.tool.erase'), <span aria-hidden>✕</span>)}
        <Button variant="ghost" onClick={() => set({ pieces: [], highlights: [] })} disabled={diagram.pieces.length === 0 && diagram.highlights.length === 0}>
          {t('chess.clear')}
        </Button>
      </div>
      <label className="flex items-center gap-2 text-sm text-slate-700">
        <input type="checkbox" className="h-4 w-4" checked={diagram.coordinates} onChange={(e) => set({ coordinates: e.target.checked })} />
        {t('chess.coordinates')}
      </label>
      <label className="flex items-center gap-2 text-sm text-slate-700">
        <input type="checkbox" className="h-4 w-4" checked={diagram.limit} disabled={!diagram.limit && !canLimit} onChange={(e) => set({ limit: e.target.checked })} />
        {t('chess.limit')}
      </label>
      <p className="text-xs text-slate-500">{!diagram.limit && !canLimit ? t('chess.limit.blocked') : t('chess.limit.help')}</p>
    </div>
  )
}
