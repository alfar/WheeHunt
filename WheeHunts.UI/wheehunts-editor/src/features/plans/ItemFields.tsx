import type { ItemDefinition } from '../../api/types'
import { TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { MediaReferenceField } from '../blocks/MediaReferenceField'
import { IdField } from './IdField'
import { StartingPlaces } from './StartingPlaces'

interface Props {
  item: ItemDefinition
  onChange: (item: ItemDefinition) => void
  /** The scenes and roles of the plan, for choosing where the item starts. */
  scenes: { id: string; title: string }[]
  characters: { id: string; name: string }[]
  /** The ids of the other items. */
  otherIds: string[]
  /** Puts the cursor in the name when the fields appear, for an item that was just made. */
  autoFocusName?: boolean
}

/**
 * What can be said about an item: its name and description, the id rules use, its picture (any picture the blocks can
 * use; in a hunt that includes the author's own photo of the real object) and where it lies when a game starts.
 */
export function ItemFields({ item, onChange, scenes, characters, otherIds, autoFocusName }: Props) {
  const t = useT()
  return (
    <div className="flex flex-col gap-3">
      <div data-tour="panel-item-name" className="flex flex-wrap items-start gap-3">
        <div className="min-w-48 flex-1">
          <TextInput label={t('item.name')} value={item.name} maxLength={50} autoFocus={autoFocusName} onChange={(e) => onChange({ ...item, name: e.target.value })} />
        </div>
        <div className="w-44">
          <IdField key={item.id} value={item.id} others={otherIds} onCommit={(id) => onChange({ ...item, id })} />
        </div>
      </div>

      <div data-tour="panel-item-look" className="flex flex-col gap-3">
        <TextInput
          label={t('item.description')}
          value={item.description ?? ''}
          maxLength={300}
          onChange={(e) => {
            const { description: _removed, ...rest } = item
            onChange(e.target.value === '' ? rest : { ...rest, description: e.target.value })
          }}
        />

        <MediaReferenceField
          label={t('item.icon')}
          value={item.icon}
          optional
          onChange={(icon) => {
            const { icon: _removed, ...rest } = item
            onChange(icon ? { ...rest, icon } : rest)
          }}
        />
      </div>

      <div data-tour="panel-item-start">
        <StartingPlaces
          places={item.start ?? []}
          scenes={scenes}
          characters={characters}
          onChange={(places) => {
            const { start: _removed, ...rest } = item
            onChange(places.length > 0 ? { ...rest, start: places } : rest)
          }}
        />
      </div>
    </div>
  )
}
