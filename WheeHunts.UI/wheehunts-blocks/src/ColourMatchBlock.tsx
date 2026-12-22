import { useState } from 'react'
import { useT, type MessageKey } from './i18n/I18n'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

const channels: { id: 'r' | 'g' | 'b'; label: MessageKey }[] = [
  { id: 'r', label: 'colour.red' },
  { id: 'g', label: 'colour.green' },
  { id: 'b', label: 'colour.blue' },
]

/** Mix a colour with three sliders. The target and the tolerance stay on the server, and a miss only says "wrong". */
export function ColourMatchBlock({ block, onAttempt }: BlockProps) {
  const t = useT()
  const [mix, setMix] = useState({ r: 128, g: 128, b: 128 })
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)

  const solved = block.solved || result?.status === 'solved'
  // A one-pixel image of the target, sent only when the author asked for it. Only accept an image data URI.
  const targetImage = str(block.content, 'targetImage')?.startsWith('data:image/png;base64,') ? str(block.content, 'targetImage') : null

  const submit = async () => {
    if (busy) return
    setBusy(true)
    setResult(await onAttempt(mix))
    setBusy(false)
  }

  return (
    <PuzzleCard prompt={str(block.content, 'prompt')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      {/* With a target (the author asked for it) the field is split: the target on the left, the mix on the right. */}
      <div className="mb-3 flex h-20 w-full overflow-hidden rounded-lg ring-1 ring-slate-300">
        {targetImage && (
          <div
            role="img"
            aria-label={t('puzzle.target-colour')}
            data-testid="target-colour"
            className="w-1/2"
            style={{ backgroundImage: `url(${targetImage})`, backgroundSize: '100% 100%', imageRendering: 'pixelated' }}
          />
        )}
        <div role="img" aria-label={t('puzzle.your-colour')} className="flex-1" style={{ backgroundColor: `rgb(${mix.r}, ${mix.g}, ${mix.b})` }} />
      </div>
      <div className="flex flex-col gap-2">
        {channels.map((c) => (
          <label key={c.id} className="flex items-center gap-3 text-base text-slate-800">
            <span className="w-12">{t(c.label)}</span>
            <input
              type="range"
              min={0}
              max={255}
              value={mix[c.id]}
              onChange={(e) => setMix({ ...mix, [c.id]: Number(e.target.value) })}
              className="h-8 flex-1"
            />
          </label>
        ))}
      </div>
      <button
        type="button"
        disabled={busy}
        onClick={() => void submit()}
        className="mt-3 w-full rounded-lg bg-teal-700 px-4 py-3 text-base font-semibold text-white active:bg-teal-800 disabled:bg-teal-300"
      >
        {t('puzzle.submit')}
      </button>
    </PuzzleCard>
  )
}
