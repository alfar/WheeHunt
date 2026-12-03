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
 * The frame every interactive block shares: the author's prompt, then either the solved message or the puzzle
 * itself, then the outcome of the last attempt. The server's feedback is a stable code; this turns it into words.
 */
export function PuzzleCard({ prompt, solved, result, children }: {
  prompt: string | null
  solved: boolean
  result: AttemptResult | null
  children: ReactNode
}) {
  const t = useT()
  return (
    <div className="rounded-xl bg-white p-4 shadow-sm ring-1 ring-slate-200">
      {prompt && <p className="mb-3 text-lg font-medium text-slate-900">{prompt}</p>}
      {solved ? <p role="status" className="text-lg font-semibold text-teal-700">✓ {t('puzzle.solved')}</p> : children}
      {!solved && result && result.status !== 'solved' && (
        <p role={result.status === 'wrong' ? 'alert' : 'status'} className={`mt-3 text-base ${result.status === 'wrong' ? 'text-red-700' : 'text-slate-700'}`}>
          {t(feedbackKeys[result.feedback ?? ''] ?? 'puzzle.feedback.other')}
        </p>
      )}
    </div>
  )
}
