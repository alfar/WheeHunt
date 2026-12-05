import type { CharacterDefinition, Connection, ItemDefinition, Scene } from '../../api/types'

export type OutlineKind = 'scene' | 'connection' | 'role' | 'item'

/** A short fact shown beside a name. The renderer words it; the tree itself knows no language. */
export type Badge = { kind: 'start' } | { kind: 'enforced' } | { kind: 'locked' } | { kind: 'count'; count: number }

export interface OutlineNode {
  /** Unique in the whole tree, even when the same thing appears in several places. */
  key: string
  kind: OutlineKind
  /** The id of the scene, connection, role or item this row stands for. */
  id: string
  label: string
  badges: Badge[]
  children: OutlineNode[]
}

export interface Outline {
  scenes: OutlineNode[]
  roles: OutlineNode[]
  items: OutlineNode[]
  connections: OutlineNode[]
}

interface PlanData {
  scenes: Pick<Scene, 'id' | 'title'>[]
  connections: Connection[]
  characters: CharacterDefinition[]
  items: ItemDefinition[]
  startSceneId: string | null
}

/**
 * The plan as an outline, like the tree of a 3D program: a group each for scenes, roles, items and connections. Under
 * a scene hang the things tied to it: the connections that leave it, the roles that start in it (with the items they
 * carry) and the items that lie on its floor. Those are references to the same roles and items that the groups list,
 * so a role or item can be found by name in its group, or by place under its scene. In the Roles group every role
 * lists the items it carries, also when it starts in no scene. `untitled` stands in for a name that is empty.
 */
export function buildOutline(plan: PlanData, untitled: string): Outline {
  const titleOf = (sceneId: string) => plan.scenes.find((s) => s.id === sceneId)?.title || untitled
  const nameOf = (x: { id: string; name: string }) => x.name || x.id

  const carried = (role: CharacterDefinition, prefix: string): OutlineNode[] =>
    plan.items.flatMap((item) =>
      (item.start ?? [])
        .filter((place) => place.character === role.id)
        .map<OutlineNode>((place) => ({
          key: `${prefix}/item:${item.id}`, kind: 'item', id: item.id, label: nameOf(item), badges: countBadge(place.count), children: [],
        })),
    )

  const scenes = plan.scenes.map<OutlineNode>((scene) => {
    const prefix = `scene:${scene.id}`
    const leaving = plan.connections
      .filter((c) => c.fromSceneId === scene.id)
      .map<OutlineNode>((c) => ({
        key: `${prefix}/connection:${c.id}`, kind: 'connection', id: c.id, label: titleOf(c.toSceneId), badges: connectionBadges(c), children: [],
      }))
    const roles = plan.characters
      .filter((role) => role.startScene === scene.id)
      .map<OutlineNode>((role) => ({
        key: `${prefix}/role:${role.id}`, kind: 'role', id: role.id, label: nameOf(role), badges: [], children: carried(role, `${prefix}/role:${role.id}`),
      }))
    const onTheFloor = plan.items.flatMap((item) =>
      (item.start ?? [])
        .filter((place) => place.scene === scene.id)
        .map<OutlineNode>((place) => ({
          key: `${prefix}/item:${item.id}`, kind: 'item', id: item.id, label: nameOf(item), badges: countBadge(place.count), children: [],
        })),
    )
    return {
      key: prefix,
      kind: 'scene',
      id: scene.id,
      label: scene.title || untitled,
      badges: scene.id === plan.startSceneId ? [{ kind: 'start' }] : [],
      children: [...leaving, ...roles, ...onTheFloor],
    }
  })

  return {
    scenes,
    // Every role lists the items it carries, whether or not it starts in a scene.
    roles: plan.characters.map((role) => ({
      key: `role:${role.id}`, kind: 'role', id: role.id, label: nameOf(role), badges: [], children: carried(role, `role:${role.id}`),
    })),
    items: plan.items.map((item) => ({ key: `item:${item.id}`, kind: 'item', id: item.id, label: nameOf(item), badges: [], children: [] })),
    connections: plan.connections.map((c) => ({
      key: `connection:${c.id}`, kind: 'connection', id: c.id, label: `${titleOf(c.fromSceneId)} → ${titleOf(c.toSceneId)}`, badges: connectionBadges(c), children: [],
    })),
  }
}

const countBadge = (count: number): Badge[] => (count > 1 ? [{ kind: 'count', count }] : [])

const connectionBadges = (c: Connection): Badge[] => (c.enforced ? [{ kind: c.unlockWhen ? 'locked' : 'enforced' }] : [])
