import { useState } from 'react'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

/** A button pressed once. The server answers solved, and a rule can react; after that the card stays on screen, inert. */
export function ButtonBlock({ block, onAttempt }: BlockProps) {
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)

  const solved = block.solved || result?.status === 'solved'

  const press = async () => {
    if (busy) return
    setBusy(true)
    const outcome = await onAttempt(true)
    setBusy(false)
    setResult(outcome)
  }

  return (
    <PuzzleCard prompt={str(block.content, 'text')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      <button
        type="button"
        onClick={() => void press()}
        disabled={busy}
        className="w-full rounded-lg bg-teal-700 px-4 py-3 text-base font-semibold text-white active:bg-teal-800 disabled:bg-teal-300"
      >
        {str(block.content, 'label')}
      </button>
    </PuzzleCard>
  )
}
