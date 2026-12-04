import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Condition, Connection } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, TextArea } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'

interface Props {
  connection: Connection
  fromTitle: string
  toTitle: string
  busy?: boolean
  /** The server's answer to the last save, for example a condition it could not read (path `$.unlockWhen.type`). */
  error?: ApiError | null
  onSave: (settings: { enforced: boolean; unlockWhen: Condition | null }) => void
  onDelete: () => void
}

/** Starting points for the condition, in the rules language. The author edits them in the box. */
const templates: { label: MessageKey; condition: Condition }[] = [
  { label: 'flow.template.flag', condition: { type: 'state', ref: { scope: 'hunt', name: 'door-open' }, value: true } },
  { label: 'flow.template.item', condition: { type: 'hasItem', item: 'key' } },
  { label: 'flow.template.puzzle', condition: { type: 'state', ref: { scope: 'puzzle', id: 'puzzle-id', name: 'solved' }, value: true } },
]

const pretty = (condition: Condition | null | undefined) => (condition ? JSON.stringify(condition, null, 2) : '')

/**
 * What one connection means: whether the scene it leads to can only be entered through it (enforced), and the
 * condition that has to hold before it opens. The condition is in the rules language (design 3.3), written as JSON for
 * now: the server reads it and says where it went wrong. Saving sends both settings together.
 */
export function ConnectionPanel({ connection, fromTitle, toTitle, busy, error, onSave, onDelete }: Props) {
  const t = useT()
  const [enforced, setEnforced] = useState(connection.enforced)
  const [text, setText] = useState(pretty(connection.unlockWhen))
  const [problem, setProblem] = useState<MessageKey | null>(null)

  const save = () => {
    if (!enforced || text.trim() === '') {
      setProblem(null)
      onSave({ enforced, unlockWhen: null })
      return
    }

    let parsed: unknown
    try {
      parsed = JSON.parse(text)
    } catch {
      setProblem('flow.condition.notJson')
      return
    }

    if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
      setProblem('flow.condition.notObject')
      return
    }

    setProblem(null)
    onSave({ enforced, unlockWhen: parsed as Condition })
  }

  return (
    <Card className="flex flex-col gap-4">
      <h3 className="text-base font-semibold text-slate-900">{t('flow.connection', { from: fromTitle, to: toTitle })}</h3>

      <label className="flex items-start gap-3 text-sm">
        <input type="checkbox" className="mt-1 h-4 w-4" checked={enforced} onChange={(e) => setEnforced(e.target.checked)} />
        <span>
          <span className="font-medium text-slate-800">{t('flow.enforced')}</span>
          <span className="block text-slate-500">{t('flow.enforced.help', { to: toTitle, from: fromTitle })}</span>
        </span>
      </label>

      <div className="flex flex-col gap-2">
        <TextArea
          label={t('flow.unlockWhen')}
          hint={enforced ? t('flow.unlockWhen.help') : t('flow.unlockWhen.needsEnforced')}
          rows={6}
          spellCheck={false}
          disabled={!enforced}
          className="font-mono text-xs"
          value={enforced ? text : ''}
          onChange={(e) => setText(e.target.value)}
        />
        {enforced && (
          <div className="flex flex-wrap gap-2" role="group" aria-label={t('flow.templates')}>
            {templates.map((template) => (
              <Button key={template.label} variant="ghost" onClick={() => setText(pretty(template.condition))}>{t(template.label)}</Button>
            ))}
          </div>
        )}
        {problem && <p role="alert" className="text-sm text-red-700">{t(problem)}</p>}
        {error && <ErrorBanner error={error} />}
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <Button variant="primary" disabled={busy} onClick={save}>{t('common.save')}</Button>
        <ConfirmButton disabled={busy} onConfirm={onDelete}>{t('flow.disconnect')}</ConfirmButton>
      </div>
    </Card>
  )
}
