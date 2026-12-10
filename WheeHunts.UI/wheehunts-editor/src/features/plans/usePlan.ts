import { useApi } from '../../api/ApiContext'
import type { Plan, PlanKind, PlanRef } from '../../api/types'
import { useLoad } from '../../hooks/useLoad'

/** The editor address of a hunt or blueprint: `/hunts/<id>` or `/blueprints/<id>`. Pages of its scenes hang under it. */
export const planPath = (plan: PlanRef) => `/${plan.kind === 'hunt' ? 'hunts' : 'blueprints'}/${plan.id}`

/** Loads a hunt or a blueprint, whichever the page is for. `key` makes it load again, as in `useLoad`. */
export function usePlan(kind: PlanKind, id: string, key: string = id) {
  const api = useApi()
  return useLoad<Plan>(() => (kind === 'hunt' ? api.getHunt(id) : api.getBlueprint(id)), `${kind}:${key}`)
}
