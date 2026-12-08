import type { ReactNode } from 'react'
import type { AttemptResult } from '../api/types'
import { useT, type MessageKey } from '../i18n/I18n'

const feedbackKeys: Record<string, MessageKey> = {
  wrong: 'puzzle.feedback.wrong',
  'next-round': 'puzzle.feedback.next-round',
  'already-cut': 'puzzle.feedback.already-cut',
  cut: 'puzzle.feedback.cut',
}

/**
 * The frame every interactive block shares: the author's prompt, the puzzle itself, then the outcome of the last
 * attempt. The server's feedback is a stable code; this turns it into words. A solved puzzle stays on screen but
 * inert (a disabled fieldset disables every control inside), with a check mark, so the kids still see which
 * puzzle they did.
 */
export function PuzzleCard({ prompt, solved, result, children }: {
  prompt: string | null
  solved: boolean
  result: AttemptResult | null
  children: ReactNode
}) {
  const t = useT()
  return (
    <div className={`rounded-xl p-4 shadow-sm ring-1 ${solved ? 'bg-teal-50 ring-teal-600' : 'bg-white ring-slate-200'}`}>
      {(prompt || solved) && (
        <div className="mb-3 flex items-start justify-between gap-3">
          <p className="text-lg font-medium text-slate-900">{prompt}</p>
          {solved && (
            <span role="status" className="shrink-0 rounded-full bg-teal-700 px-3 py-1 text-sm font-semibold text-white">✓ {t('puzzle.solved')}</span>
          )}
        </div>
      )}
      <fieldset disabled={solved} className={`m-0 min-w-0 border-0 p-0 ${solved ? 'opacity-70' : ''}`}>
        {children}
      </fieldset>
      {!solved && result && result.status !== 'solved' && (
        <p role={result.status === 'wrong' ? 'alert' : 'status'} className={`mt-3 text-base ${result.status === 'wrong' ? 'text-red-700' : 'text-slate-700'}`}>
          {t(feedbackKeys[result.feedback ?? ''] ?? 'puzzle.feedback.other')}
        </p>
      )}
    </div>
  )
}
