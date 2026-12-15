import type { ValidationIssue } from '../../api/types'
import { useT, type MessageKey, type Translate } from '../../i18n/I18n'

interface Props {
  issues: ValidationIssue[]
  /** The title of a scene by id, for the messages that name scenes. */
  sceneTitle?: (sceneId: string) => string
  /** Shown when there is nothing to report. */
  emptyText?: string
  /** Lets the author jump to what an issue is about (a scene or a connection), when the page can show it. */
  onShow?: (issue: ValidationIssue) => void
}

/**
 * What the validator found, worded for the author. The server only sends stable codes (and the ids they are about);
 * the words are here, in both languages. A code this version does not know is shown as it is, never hidden.
 */
export function issueMessage(issue: ValidationIssue, t: Translate, sceneTitle: (sceneId: string) => string = (id) => id): string {
  const subject = issue.subject ?? ''
  switch (issue.code) {
    case 'plan.empty': return t('check.plan.empty')
    case 'plan.no-start-scene': return t('check.plan.no-start-scene')
    case 'scene.unreachable': return t('check.scene.unreachable', { scene: sceneTitle(subject) })
    case 'connection.lock.unsatisfiable':
      return t('check.connection.lock.unsatisfiable', { from: sceneTitle(issue.parameters?.from ?? ''), to: sceneTitle(issue.parameters?.to ?? '') })
    case 'item.unknown': return t('check.item.unknown', { item: subject })
    case 'rule.puzzle.unknown': return t('check.rule.puzzle.unknown', { puzzle: subject })
    case 'rule.scene.unknown': return t('check.rule.scene.unknown', { scene: subject })
    case 'rule.time-event.unsupported': return t('check.rule.time-event.unsupported', { rule: subject })
    case 'hunt.field.missing':
      return t('check.hunt.field.missing', { scene: sceneTitle(issue.parameters?.scene ?? ''), field: issue.parameters?.field ?? '' })
    case 'hunt.start.no-role-picker': return t('check.hunt.start.no-role-picker')
    case 'qrpieces.part.unobtainable': return t('check.qrpieces.part.unobtainable', { scene: sceneTitle(subject), parts: issue.parameters?.parts ?? '' })
    case 'qrpieces.pieces.differ': return t('check.qrpieces.pieces.differ', { scene: sceneTitle(subject) })
    default: return t('check.unknown', { code: issue.code })
  }
}

/** Whether the page can show what an issue is about. */
export const canShow = (issue: ValidationIssue) =>
  ['scene.unreachable', 'connection.lock.unsatisfiable', 'hunt.field.missing', 'hunt.start.no-role-picker', 'qrpieces.part.unobtainable', 'qrpieces.pieces.differ'].includes(issue.code)

export function ValidationList({ issues, sceneTitle, emptyText, onShow }: Props) {
  const t = useT()
  if (issues.length === 0) return <p className="text-sm text-slate-500">{emptyText ?? t('check.none')}</p>

  const severity: Record<ValidationIssue['severity'], { label: MessageKey; style: string }> = {
    error: { label: 'check.severity.error', style: 'bg-red-50 text-red-900 ring-red-200' },
    warning: { label: 'check.severity.warning', style: 'bg-amber-50 text-amber-900 ring-amber-200' },
  }

  return (
    <ul className="flex flex-col gap-2">
      {issues.map((issue, index) => (
        <li key={`${issue.code}-${issue.subject ?? ''}-${index}`} className={`flex items-start justify-between gap-3 rounded-md p-3 text-sm ring-1 ${severity[issue.severity].style}`}>
          <p>
            <span className="mr-2 font-semibold">{t(severity[issue.severity].label)}:</span>
            {issueMessage(issue, t, sceneTitle)}
          </p>
          {onShow && canShow(issue) && (
            <button type="button" className="shrink-0 font-medium underline" onClick={() => onShow(issue)}>{t('check.show')}</button>
          )}
        </li>
      ))}
    </ul>
  )
}
