import { createContext } from 'react'

/**
 * The editor's page preview lets the author click a block on the sheet to pick it. Printing has no such thing: without a
 * provider every block is drawn as it is.
 */
export const HandoutSelection = createContext<{ selectedId: string | null; onSelect: (id: string) => void } | null>(null)
