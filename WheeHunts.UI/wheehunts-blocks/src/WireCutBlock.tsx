import { useState } from 'react'
import { useT, type MessageKey } from './i18n/I18n'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

const wireColours: Record<string, { bar: string; name: MessageKey }> = {
  red: { bar: 'bg-red-600', name: 'colour.red' },
  blue: { bar: 'bg-blue-600', name: 'colour.blue' },
  yellow: { bar: 'bg-yellow-400', name: 'colour.yellow' },
  green: { bar: 'bg-green-600', name: 'colour.green' },
  black: { bar: 'bg-slate-900', name: 'colour.black' },
  white: { bar: 'bg-white ring-1 ring-slate-300', name: 'colour.white' },
}

/** Wires to cut in the right order. The server remembers which are cut and resets them on a mistake. */
export function WireCutBlock({ block, onAttempt }: BlockProps) {
  const t = useT()
  const wires = Array.isArray(block.content.wires) ? (block.content.wires as string[]) : []
  const cut = Array.isArray(block.content.cut) ? (block.content.cut as number[]) : []
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)

  const solved = block.solved || result?.status === 'solved'

  const snip = async (index: number) => {
    if (busy) return
    setBusy(true)
    setResult(await onAttempt(index))
    setBusy(false)
  }

  return (
    <PuzzleCard prompt={str(block.content, 'prompt')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      <ul className="flex flex-col gap-2">
        {wires.map((colour, index) => {
          const style = wireColours[colour] ?? wireColours.black
          const isCut = solved || cut.includes(index) // a solved puzzle has every wire cut
          return (
            <li key={index}>
              <button
                type="button"
                disabled={busy || isCut}
                aria-label={t(isCut ? 'puzzle.wire-cut' : 'puzzle.wire-cut-it', { colour: t(style.name) })}
                onClick={() => void snip(index)}
                className="flex h-12 w-full items-center gap-1 disabled:cursor-default"
              >
                <span className={`h-3 flex-1 rounded-full ${style.bar} ${isCut ? 'opacity-30' : ''}`} />
                <span aria-hidden="true" className="text-xl">{isCut ? '✂' : ''}</span>
                <span className={`h-3 flex-1 rounded-full ${style.bar} ${isCut ? 'opacity-30' : ''}`} />
              </button>
            </li>
          )
        })}
      </ul>
    </PuzzleCard>
  )
}
