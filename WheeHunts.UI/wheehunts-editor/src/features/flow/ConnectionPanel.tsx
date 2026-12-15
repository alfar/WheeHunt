import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Condition, Connection } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { ConditionEditor } from '../rules/ConditionEditor'
import { noRefs, type PlanRefs } from '../rules/refs'

interface Props {
  connection: Connection
  fromTitle: string
  toTitle: string
  /** What the lock can point at: the scenes, puzzles and items of the plan. */
  refs?: PlanRefs
  /** Flag names the plan already uses, offered while typing one. */
  flags?: string[]
  busy?: boolean
  /** The server's answer to the last save, for example a condition it could not read (path `$.unlockWhen.type`). */
  error?: ApiError | null
  onSave: (settings: { enforced: boolean; unlockWhen: Condition | null }) => void
  onDelete: () => void
}

/**
 * What one connection means: whether the scene it leads to can only be entered through it (enforced), and the
 * condition that has to hold before it opens. The condition is built from pickers ("this puzzle is solved") by the
 * same editor the rules use; one the builder cannot show is edited as JSON. Saving sends both settings together.
 */
export function ConnectionPanel({ connection, fromTitle, toTitle, refs = noRefs, flags, busy, error, onSave, onDelete }: Props) {
  const t = useT()
  const [enforced, setEnforced] = useState(connection.enforced)
  const [condition, setCondition] = useState<Condition | null>(connection.unlockWhen ?? null)

  return (
    <Card className="flex flex-col gap-4">
      <h3 className="text-base font-semibold text-slate-900">{t('flow.connection', { from: fromTitle, to: toTitle })}</h3>

      <label data-tour="panel-conn-enforced" className="flex items-start gap-3 text-sm">
        <input type="checkbox" className="mt-1 h-4 w-4" checked={enforced} onChange={(e) => setEnforced(e.target.checked)} />
        <span>
          <span className="font-medium text-slate-800">{t('flow.enforced')}</span>
          <span className="block text-slate-500">{t('flow.enforced.help', { to: toTitle, from: fromTitle })}</span>
        </span>
      </label>

      <div data-tour={enforced ? 'panel-conn-unlock' : undefined} className="flex flex-col gap-2">
        {enforced
          ? (
            <>
              <ConditionEditor label={t('flow.unlockWhen')} value={condition} onChange={setCondition} refs={refs} flags={flags} />
              <p className="text-xs text-slate-500">{t('flow.unlockWhen.help')}</p>
            </>
          )
          : <p className="text-sm text-slate-500">{t('flow.unlockWhen.needsEnforced')}</p>}
        {error && <ErrorBanner error={error} />}
      </div>

      <div data-tour="panel-conn-save" className="flex flex-wrap items-center justify-between gap-3">
        <Button variant="primary" disabled={busy} onClick={() => onSave({ enforced, unlockWhen: enforced ? condition : null })}>{t('common.save')}</Button>
        <ConfirmButton disabled={busy} onConfirm={onDelete}>{t('flow.disconnect')}</ConfirmButton>
      </div>
    </Card>
  )
}
