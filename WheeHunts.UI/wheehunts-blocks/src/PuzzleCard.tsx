import type { ReactNode } from 'react'
import type { AttemptResult } from './types'
import { useT, type MessageKey } from './i18n/I18n'

const feedbackKeys: Record<string, MessageKey> = {
  wrong: 'puzzle.feedback.wrong',
  'next-round': 'puzzle.feedback.next-round',
  'already-cut': 'puzzle.feedback.already-cut',
  cut: 'puzzle.feedback.cut',
  placed: 'puzzle.feedback.placed',
  'already-placed': 'puzzle.feedback.already-placed',
}

/**
 * The wrapper every interactive block shares (it draws no box of its own): the author's prompt, the puzzle itself, then the outcome of the last
 * attempt. The server's feedback is a stable code; this turns it into words. A solved puzzle stays on screen but
 * inert (a disabled fieldset disables every control inside), with a check mark, so the kids still see which
 * puzzle they did.
 */
export function PuzzleCard({ prompt, solved, showSolved = false, result, children }: {
  prompt: string | null
  solved: boolean
  /** Whether a solved puzzle says "Solved!" (the author's `showSolved`). The puzzle is dimmed and inert either way. */
  showSolved?: boolean
  result: AttemptResult | null
  children: ReactNode
}) {
  const t = useT()
  return (
    // No background, border or padding of its own: a `backdrop` block around the puzzle (or a `box`) gives it a look.
    <div>
      {(prompt || (solved && showSolved)) && (
        <div className="mb-3 flex items-start justify-between gap-3">
          <p className="text-lg font-medium text-slate-900">{prompt}</p>
          {solved && showSolved && (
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
