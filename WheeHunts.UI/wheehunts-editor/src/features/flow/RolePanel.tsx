import type { ApiError } from '../../api/ApiError'
import type { CharacterDefinition } from '../../api/types'
import { HelpIcon } from '../../components/HelpIcon'
import { Card, ConfirmButton, ErrorBanner, SaveBar } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { RoleFields } from '../plans/RoleFields'
import type { SaveInfo } from '../plans/useDefinitions'

interface Props {
  role: CharacterDefinition
  otherIds: string[]
  scenes: { id: string; title: string }[]
  /** How saving the roles is going: they save themselves after a change. */
  save: SaveInfo
  /** The server's answer to the last save, when it was about this role or about the list as a whole. */
  error?: ApiError | null
  /** Puts the cursor in the name, for a role that was just made. */
  autoFocusName?: boolean
  onChange: (role: CharacterDefinition) => void
  onDelete: () => void
}

/** One role, edited from the outline. It saves itself, like the blocks of a scene. */
export function RolePanel({ role, otherIds, scenes, save, error, autoFocusName, onChange, onDelete }: Props) {
  const t = useT()
  return (
    <Card className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2">
          <h3 className="text-base font-semibold text-slate-900">{role.name || role.id}</h3>
          <HelpIcon topic={t('outline.group.roles')}>{t('plan.characters.help')}</HelpIcon>
        </div>
        <div data-tour="panel-role-save"><SaveBar status={save.status} onSave={() => void save.saveNow()} /></div>
      </div>
      <RoleFields role={role} onChange={onChange} scenes={scenes} otherIds={otherIds} autoFocusName={autoFocusName} />
      {error && <ErrorBanner error={error} />}
      <div className="border-t border-slate-200 pt-4">
        <ConfirmButton onConfirm={onDelete}>{t('role.delete')}</ConfirmButton>
      </div>
    </Card>
  )
}
