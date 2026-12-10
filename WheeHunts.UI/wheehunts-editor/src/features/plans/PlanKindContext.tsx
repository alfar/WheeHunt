import { createContext, useContext, type ReactNode } from 'react'
import type { PlanKind } from '../../api/types'

/**
 * Whether what is being edited is a hunt or a blueprint. A few small things depend on it deep inside the editor (which
 * visibility an uploaded picture gets), and passing it down through every block editor would touch them all. A blueprint is
 * the default, because it is the stricter of the two.
 */
const PlanKindContext = createContext<PlanKind>('blueprint')

export function PlanKindProvider({ kind, children }: { kind: PlanKind; children: ReactNode }) {
  return <PlanKindContext.Provider value={kind}>{children}</PlanKindContext.Provider>
}

export const usePlanKind = () => useContext(PlanKindContext)

/**
 * A blueprint is shareable, so its pictures must be public. A hunt is private to its author, so a picture uploaded into
 * it is a private photo (it may show someone's home); phones get it as a short-lived signed address.
 */
export const useUploadVisibility = (): 'public' | 'private' => (usePlanKind() === 'hunt' ? 'private' : 'public')
