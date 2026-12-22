import { useState } from 'react'
import { useT } from './i18n/I18n'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

export function CodeWordBlock({ block, onAttempt }: BlockProps) {
  const t = useT()
  const [value, setValue] = useState('')
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)

  const solved = block.solved || result?.status === 'solved'

  const submit = async () => {
    if (value.trim() === '' || busy) return
    setBusy(true)
    const outcome = await onAttempt(value.trim())
    setBusy(false)
    setResult(outcome)
  }

  return (
    <PuzzleCard prompt={str(block.content, 'prompt')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      <form onSubmit={(e) => { e.preventDefault(); void submit() }} className="flex flex-col gap-3">
        <input
          aria-label={t('puzzle.answer')}
          placeholder={t('puzzle.answer')}
          value={value}
          onChange={(e) => setValue(e.target.value)}
          autoCapitalize="none"
          autoComplete="off"
          autoCorrect="off"
          spellCheck={false}
          maxLength={200}
          className="w-full rounded-lg border border-slate-300 px-4 py-3 text-base focus:border-teal-600 focus:outline-2 focus:outline-teal-600"
        />
        <button
          type="submit"
          disabled={busy || value.trim() === ''}
          className="rounded-lg bg-teal-700 px-4 py-3 text-base font-semibold text-white active:bg-teal-800 disabled:bg-teal-300"
        >
          {t('puzzle.submit')}
        </button>
      </form>
    </PuzzleCard>
  )
}
