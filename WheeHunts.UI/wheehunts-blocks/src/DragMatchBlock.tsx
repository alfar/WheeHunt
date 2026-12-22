import { useMemo, useRef, useState, type PointerEvent } from 'react'
import { useT } from './i18n/I18n'
import { MediaImage, type ImageView } from './MediaImage'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

interface Piece { id: number; image: ImageView | null; alt: string }
interface Target { id: number; image: ImageView | null; piece: number | null }

/** A finger that moves less than this (in pixels) between touching and lifting is a tap, not a drag. */
const tapDistance = 8

/** Pieces in a random order that stays the same while the block is on screen. */
function shuffled<T>(list: T[]): T[] {
  const copy = [...list]
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[copy[i], copy[j]] = [copy[j], copy[i]]
  }
  return copy
}

/**
 * Drag each picture to its own area. The server says which drop is right, so a wrong one simply snaps back. A tap on
 * a piece and then on an area does the same as a drag, for anyone who cannot drag (and for a keyboard).
 */
export function DragMatchBlock({ block, onAttempt }: BlockProps) {
  const t = useT()
  const pieces = Array.isArray(block.content.pieces) ? (block.content.pieces as Piece[]) : []
  const targets = Array.isArray(block.content.targets) ? (block.content.targets as Target[]) : []
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)
  const [selected, setSelected] = useState<number | null>(null)
  const [drag, setDrag] = useState<{ id: number; x: number; y: number } | null>(null)
  const start = useRef<{ x: number; y: number } | null>(null)

  const solved = block.solved || result?.status === 'solved'
  const placed = new Set(targets.flatMap((target) => (target.piece === null ? [] : [target.piece])))
  const order = useMemo(() => shuffled(pieces.map((p) => p.id)), [pieces.length]) // eslint-disable-line react-hooks/exhaustive-deps
  const loose = order.flatMap((id) => pieces.find((p) => p.id === id && !placed.has(id)) ?? [])

  const drop = async (piece: number, target: number) => {
    if (busy) return
    setBusy(true)
    setSelected(null)
    setResult(await onAttempt({ piece, target }))
    setBusy(false)
  }

  const down = (e: PointerEvent<HTMLElement>, id: number) => {
    if (busy || solved) return
    e.currentTarget.setPointerCapture(e.pointerId)
    start.current = { x: e.clientX, y: e.clientY }
    setDrag({ id, x: 0, y: 0 })
  }

  const move = (e: PointerEvent<HTMLElement>) => {
    if (!start.current) return
    const { x, y } = start.current
    setDrag((d) => (d ? { ...d, x: e.clientX - x, y: e.clientY - y } : d))
  }

  const up = (e: PointerEvent<HTMLElement>) => {
    if (!start.current || !drag) return
    const moved = Math.hypot(e.clientX - start.current.x, e.clientY - start.current.y)
    const id = drag.id
    start.current = null
    setDrag(null)
    if (moved < tapDistance) {
      setSelected((s) => (s === id ? null : id))
      return
    }
    // The piece is under the finger, so look through it at what lies below.
    const under = document.elementsFromPoint(e.clientX, e.clientY).find((el) => el instanceof HTMLElement && el.dataset.target !== undefined)
    if (under instanceof HTMLElement) void drop(id, Number(under.dataset.target))
  }

  const cancel = () => {
    start.current = null
    setDrag(null)
  }

  return (
    <PuzzleCard prompt={str(block.content, 'prompt')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
        {targets.map((target, index) => {
          const filled = target.piece === null ? null : pieces.find((p) => p.id === target.piece)
          return (
            <button
              key={target.id}
              type="button"
              data-target={target.id}
              disabled={busy || solved || filled !== null || selected === null}
              aria-label={filled ? filled.alt : t('puzzle.drag-match.area', { n: index + 1 })}
              onClick={() => selected !== null && void drop(selected, target.id)}
              className={`flex aspect-square items-center justify-center overflow-hidden rounded-xl p-1 disabled:cursor-default ${
                filled
                  ? 'bg-teal-100 ring-2 ring-teal-600'
                  : `border-2 border-dashed ${selected !== null ? 'border-teal-600 bg-teal-50' : 'border-slate-300 bg-slate-50'}`
              }`}
            >
              {filled ? (
                <MediaImage image={filled.image} alt="" className="max-h-full max-w-full object-contain" />
              ) : (
                <MediaImage image={target.image} alt="" className="max-h-full max-w-full object-contain opacity-30 grayscale" />
              )}
            </button>
          )
        })}
      </div>

      {loose.length > 0 && !solved && (
        <ul className="mt-4 flex flex-wrap justify-center gap-3">
          {loose.map((piece) => {
            const dragging = drag?.id === piece.id
            return (
              <li
                key={piece.id}
                role="button"
                tabIndex={0}
                aria-pressed={selected === piece.id}
                aria-label={piece.alt}
                onPointerDown={(e) => down(e, piece.id)}
                onPointerMove={move}
                onPointerUp={up}
                onPointerCancel={cancel}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault()
                    setSelected((s) => (s === piece.id ? null : piece.id))
                  }
                }}
                style={dragging ? { transform: `translate(${drag.x}px, ${drag.y}px)`, zIndex: 10 } : undefined}
                className={`flex size-20 touch-none select-none items-center justify-center rounded-lg bg-white p-1 shadow ${
                  dragging ? 'cursor-grabbing shadow-lg' : 'cursor-grab'
                } ${selected === piece.id ? 'ring-4 ring-teal-600' : 'ring-1 ring-slate-300'}`}
              >
                <MediaImage image={piece.image} alt="" className="pointer-events-none max-h-full max-w-full object-contain" />
              </li>
            )
          })}
        </ul>
      )}
    </PuzzleCard>
  )
}
