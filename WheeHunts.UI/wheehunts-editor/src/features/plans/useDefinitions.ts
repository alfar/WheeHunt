import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Blueprint, CharacterDefinition, ItemDefinition } from '../../api/types'
import { useAutosave, type SaveStatus } from '../../hooks/useAutosave'

/** How saving one of the lists is going. */
export interface SaveInfo {
  status: SaveStatus
  error: ApiError | null
  saveNow: () => Promise<void>
}

/**
 * The roles and the items of a plan, as they are being edited. They save themselves shortly after the last change,
 * like the blocks of a scene. The outline, the graph and the panels all read these, so a change shows everywhere at
 * once. A change to one that others depend on (a role's id, a role or a scene that goes away) is carried into the
 * other list here, so the two never disagree and the server never gets an item that starts with a role that is gone.
 */
export interface Definitions {
  characters: CharacterDefinition[]
  items: ItemDefinition[]
  charactersSave: SaveInfo
  itemsSave: SaveInfo
  /** Adds a role with a new id and returns that id. */
  addRole: () => string
  /** Replaces the role with this id. A new id is carried into the starting places of items. */
  changeRole: (id: string, next: CharacterDefinition) => void
  /** Removes a role, and the places where items start with it. */
  removeRole: (id: string) => void
  addItem: () => string
  changeItem: (id: string, next: ItemDefinition) => void
  removeItem: (id: string) => void
  /** Call after a scene was removed: roles that started in it start nowhere, and items no longer start on its floor. */
  sceneRemoved: (sceneId: string) => void
}

export const newCharacter = (): CharacterDefinition => ({ id: `role-${crypto.randomUUID().slice(0, 8)}`, name: '' })

export const newItem = (): ItemDefinition => ({ id: `item-${crypto.randomUUID().slice(0, 8)}`, name: '' })

const withoutPlaces = (item: ItemDefinition, drop: (place: NonNullable<ItemDefinition['start']>[number]) => boolean): ItemDefinition => {
  if (!item.start?.some(drop)) return item
  const { start: _removed, ...rest } = item
  const kept = item.start.filter((place) => !drop(place))
  return kept.length > 0 ? { ...rest, start: kept } : rest
}

export function useDefinitions(plan: Pick<Blueprint, 'id' | 'characters' | 'items'>): Definitions {
  const api = useApi()
  const characters = useAutosave<CharacterDefinition[]>(plan.characters, async (list) => { await api.setCharacters(plan.id, list) })
  const items = useAutosave<ItemDefinition[]>(plan.items, async (list) => { await api.setItems(plan.id, list) })

  return {
    characters: characters.value,
    items: items.value,
    charactersSave: { status: characters.status, error: characters.error, saveNow: characters.saveNow },
    itemsSave: { status: items.status, error: items.error, saveNow: items.saveNow },

    addRole: () => {
      const role = newCharacter()
      characters.update((list) => [...list, role])
      return role.id
    },
    changeRole: (id, next) => {
      characters.update((list) => list.map((c) => (c.id === id ? next : c)))
      if (next.id !== id) {
        items.update((list) => list.map((item) => ({
          ...item,
          ...(item.start ? { start: item.start.map((p) => (p.character === id ? { ...p, character: next.id } : p)) } : {}),
        })))
      }
    },
    removeRole: (id) => {
      characters.update((list) => list.filter((c) => c.id !== id))
      items.update((list) => list.map((item) => withoutPlaces(item, (p) => p.character === id)))
    },

    addItem: () => {
      const item = newItem()
      items.update((list) => [...list, item])
      return item.id
    },
    changeItem: (id, next) => items.update((list) => list.map((item) => (item.id === id ? next : item))),
    removeItem: (id) => items.update((list) => list.filter((item) => item.id !== id)),

    sceneRemoved: (sceneId) => {
      // Only touch a list when the scene was in it, so nothing is saved for no reason.
      if (characters.value.some((c) => c.startScene === sceneId)) {
        characters.update((list) => list.map((c) => {
          if (c.startScene !== sceneId) return c
          const { startScene: _removed, ...rest } = c
          return rest
        }))
      }

      if (items.value.some((item) => item.start?.some((p) => p.scene === sceneId))) {
        items.update((list) => list.map((item) => withoutPlaces(item, (p) => p.scene === sceneId)))
      }
    },
  }
}
