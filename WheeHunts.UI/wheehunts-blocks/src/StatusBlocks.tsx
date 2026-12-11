import { useT } from './i18n/I18n'
import { MediaImage, type ImageView } from './MediaImage'
import { usePlayActions } from './PlayActions'
import type { BlockProps } from './types'

/** One pile of an item as the server sends it for a status block. */
interface ItemView {
  item: string
  count: number
  name: string
  description: string | null
  icon: ImageView | null
}

interface CharacterRef {
  id: string
  name: string
}

/** "You are the Knight." Shows nothing before a role is chosen. */
export function CurrentCharacterBlock({ block }: BlockProps) {
  const t = useT()
  const character = block.content.character as CharacterRef | null | undefined
  if (!character) return null
  return <p className="text-sm text-slate-500">{t('character.playing', { name: character.name })}</p>
}

/**
 * The roles this phone can swap to (the server lists only those in the same scene), with the one it plays marked.
 * Hidden when there is no other role to swap to.
 */
export function CharacterPickerBlock({ block }: BlockProps) {
  const t = useT()
  const { onChooseCharacter } = usePlayActions()
  const characters = (block.content.characters as CharacterRef[] | undefined) ?? []
  const currentId = block.content.currentId as string | null | undefined
  if (characters.every((c) => c.id === currentId)) return null
  return (
    <section className="flex flex-col gap-2">
      {/* A phone with no role yet is choosing for the first time: ask it plainly, and make the choices big. */}
      {currentId ? (
        <h2 className="text-sm font-semibold uppercase tracking-wide text-slate-500">{t('character.change')}</h2>
      ) : (
        <h2 className="text-2xl font-bold text-slate-900">{t('character.pick')}</h2>
      )}
      <div className={currentId ? 'flex flex-wrap gap-2' : 'flex flex-col gap-3'}>
        {characters.map((c) => (
          <button
            key={c.id}
            type="button"
            aria-pressed={c.id === currentId}
            onClick={() => c.id !== currentId && onChooseCharacter(c.id)}
            className={`rounded-lg ${currentId ? 'px-3 py-2 text-base font-medium' : 'p-4 text-left text-lg font-semibold'} ring-1 ${c.id === currentId ? 'bg-teal-700 text-white ring-teal-700' : 'bg-white text-slate-800 ring-slate-300 active:bg-slate-50'}`}
          >
            {c.name}
          </button>
        ))}
      </div>
    </section>
  )
}

/** What the Character carries. Each thing can be put down. */
export function InventoryBlock({ block }: BlockProps) {
  const t = useT()
  const { onDrop } = usePlayActions()
  return <ItemList title={t('items.carrying')} items={itemsOf(block.content)} action={t('items.drop')} onAction={onDrop} />
}

/** What lies in the scene. Each thing can be picked up. */
export function RoomItemsBlock({ block }: BlockProps) {
  const t = useT()
  const { onTake } = usePlayActions()
  return <ItemList title={t('items.here')} items={itemsOf(block.content)} action={t('items.take')} onAction={onTake} />
}

const itemsOf = (content: Record<string, unknown>) => (content.items as ItemView[] | undefined) ?? []

function ItemList({ title, items, action, onAction }: { title: string; items: ItemView[]; action: string; onAction: (item: string) => void }) {
  const t = useT()
  return (
    <section>
      <h2 className="mb-2 text-sm font-semibold uppercase tracking-wide text-slate-500">{title}</h2>
      {items.length === 0 ? (
        <p className="text-sm text-slate-400">{t('items.nothing')}</p>
      ) : (
        <ul className="flex flex-col gap-2">
          {items.map((stack) => (
            <li key={stack.item} className="flex items-center gap-3 rounded-lg bg-white px-3 py-2 ring-1 ring-slate-200">
              <MediaImage image={stack.icon} alt="" className="h-10 w-10 shrink-0 rounded object-contain" />
              <div className="min-w-0 flex-1">
                <p className="text-base">{stack.name}{stack.count > 1 && <span className="text-slate-500"> × {stack.count}</span>}</p>
                {stack.description && <p className="text-sm text-slate-500">{stack.description}</p>}
              </div>
              <button type="button" className="rounded-md px-3 py-1 text-sm font-medium text-teal-700 ring-1 ring-teal-300 active:bg-teal-50" onClick={() => onAction(stack.item)}>
                {action}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
