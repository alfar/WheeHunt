import { createContext, useContext } from 'react'

/**
 * What a status block can do for the player: take or drop an item, take another role. The game screen provides
 * the real ones; a story gets no-ops unless it supplies its own, so a block never needs to know about the server.
 */
export interface PlayActions {
  onTake: (item: string) => void
  onDrop: (item: string) => void
  onChooseCharacter: (characterId: string) => void
}

const none: PlayActions = { onTake: () => {}, onDrop: () => {}, onChooseCharacter: () => {} }

export const PlayActionsContext = createContext<PlayActions>(none)

export const usePlayActions = () => useContext(PlayActionsContext)
