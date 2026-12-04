import type { ApiError } from '../../api/ApiError'
import type { ItemDefinition } from '../../api/types'
import { Button, Card, ErrorBanner, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { MediaReferenceField } from '../blocks/MediaReferenceField'
import { StartingPlaces } from './StartingPlaces'

interface Props {
  items: ItemDefinition[]
  onChange: (items: ItemDefinition[]) => void
  /** The scenes and roles of the plan, for choosing where an item starts. */
  scenes: { id: string; title: string }[]
  characters: { id: string; name: string }[]
  /** A save error; one whose path points at an item (`$[1].icon.mediaId`) shows on that item. */
  error?: ApiError | null
}

export const newItem = (): ItemDefinition => ({ id: `item-${crypto.randomUUID().slice(0, 8)}`, name: '' })

/**
 * The things players can carry or find. Rules refer to an item by its id (shown, and changeable, though a change
 * breaks rules that use it); players see the name, description and icon. The icon is any picture the blocks can
 * use, including a slot the parent fills with a photo of the real object.
 */
export function ItemsEditor({ items, onChange, scenes, characters, error }: Props) {
  const t = useT()
  const replace = (index: number, next: ItemDefinition) => onChange(items.map((c, i) => (i === index ? next : c)))

  return (
    <div className="flex flex-col gap-3">
      {items.length === 0 && <p className="text-sm text-slate-500">{t('items.none')}</p>}
      {items.map((item, index) => (
        <Card key={index} className="flex flex-col gap-3">
          <div className="flex items-end gap-3">
            <div className="flex-1">
              <TextInput label={t('item.name')} value={item.name} maxLength={50} onChange={(e) => replace(index, { ...item, name: e.target.value })} />
            </div>
            <div className="w-40">
              <TextInput label={t('definition.id')} value={item.id} maxLength={64} onChange={(e) => replace(index, { ...item, id: e.target.value })} />
            </div>
            <Button variant="ghost" onClick={() => onChange(items.filter((_, i) => i !== index))} aria-label={t('common.delete')}>✕</Button>
          </div>
          <TextInput
            label={t('item.description')}
            value={item.description ?? ''}
            maxLength={300}
            onChange={(e) => {
              const { description: _removed, ...rest } = item
              replace(index, e.target.value === '' ? rest : { ...rest, description: e.target.value })
            }}
          />
          <MediaReferenceField
            label={t('item.icon')}
            value={item.icon}
            optional
            onChange={(icon) => {
              const { icon: _removed, ...rest } = item
              replace(index, icon ? { ...rest, icon } : rest)
            }}
          />
          <StartingPlaces
            places={item.start ?? []}
            scenes={scenes}
            characters={characters}
            onChange={(places) => {
              const { start: _removed, ...rest } = item
              replace(index, places.length > 0 ? { ...rest, start: places } : rest)
            }}
          />
          {error?.blockIndex === index && <ErrorBanner error={error} />}
        </Card>
      ))}
      {error && error.blockIndex === null && <ErrorBanner error={error} />}
      <div>
        <Button onClick={() => onChange([...items, newItem()])}>+ {t('items.add')}</Button>
      </div>
    </div>
  )
}
