import type { ApiError } from '../../api/ApiError'
import type { ItemDefinition } from '../../api/types'
import { HelpIcon } from '../../components/HelpIcon'
import { Card, ConfirmButton, ErrorBanner, SaveBar } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { ItemFields } from '../plans/ItemFields'
import type { SaveInfo } from '../plans/useDefinitions'

interface Props {
  item: ItemDefinition
  otherIds: string[]
  scenes: { id: string; title: string }[]
  characters: { id: string; name: string }[]
  /** How saving the items is going: they save themselves after a change. */
  save: SaveInfo
  /** The server's answer to the last save, when it was about this item or about the list as a whole. */
  error?: ApiError | null
  /** Puts the cursor in the name, for an item that was just made. */
  autoFocusName?: boolean
  onChange: (item: ItemDefinition) => void
  onDelete: () => void
}

/** One item, edited from the outline. It saves itself, like the blocks of a scene. */
export function ItemPanel({ item, otherIds, scenes, characters, save, error, autoFocusName, onChange, onDelete }: Props) {
  const t = useT()
  return (
    <Card className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2">
          <h3 className="text-base font-semibold text-slate-900">{item.name || item.id}</h3>
          <HelpIcon topic={t('outline.group.items')}>{t('plan.items.help')}</HelpIcon>
        </div>
        <div data-tour="panel-item-save"><SaveBar status={save.status} onSave={() => void save.saveNow()} /></div>
      </div>
      <ItemFields item={item} onChange={onChange} scenes={scenes} characters={characters} otherIds={otherIds} autoFocusName={autoFocusName} />
      {error && <ErrorBanner error={error} />}
      <div className="border-t border-slate-200 pt-4">
        <ConfirmButton onConfirm={onDelete}>{t('item.delete')}</ConfirmButton>
      </div>
    </Card>
  )
}
