import { useState } from 'react'
import type { AttemptResult } from '../api/types'
import { useT } from '../i18n/I18n'
import { str, type BlockProps } from './types'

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
    if (outcome?.status === 'solved') setValue('')
  }

  return (
    <div className="rounded-xl bg-white p-4 shadow-sm ring-1 ring-slate-200">
      {str(block.content, 'prompt') && <p className="mb-3 text-lg font-medium text-slate-900">{str(block.content, 'prompt')}</p>}

      {solved ? (
        <p role="status" className="text-lg font-semibold text-teal-700">✓ {t('puzzle.solved')}</p>
      ) : (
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
          {result && result.status !== 'solved' && (
            <p role="alert" className="text-base text-red-700">
              {result.feedback === 'wrong' ? t('puzzle.feedback.wrong') : t('puzzle.feedback.other')}
            </p>
          )}
        </form>
      )}
    </div>
  )
}
