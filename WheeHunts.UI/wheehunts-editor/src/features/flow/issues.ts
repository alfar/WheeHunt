import type { Connection, ValidationIssue } from '../../api/types'

/**
 * The scene a check is about, so the map and the tree can mark it. An issue about a lock belongs to the scene the lock
 * leaves; an issue about the plan as a whole (no scenes, no start scene) belongs to none.
 */
export function sceneOfIssue(issue: ValidationIssue, connections: Connection[]): string | null {
  switch (issue.code) {
    case 'scene.unreachable':
    case 'hunt.start.no-role-picker':
    case 'qrpieces.part.unobtainable':
    case 'qrpieces.pieces.differ':
      return issue.subject ?? null
    case 'hunt.field.missing':
      return issue.parameters?.scene ?? null
    case 'connection.lock.unsatisfiable':
      return connections.find((c) => c.id === issue.subject)?.fromSceneId ?? null
    default:
      return null
  }
}

/** The ids of the scenes that have something to look at. */
export function scenesWithIssues(issues: ValidationIssue[], connections: Connection[]): ReadonlySet<string> {
  const ids = new Set<string>()
  for (const issue of issues) {
    const id = sceneOfIssue(issue, connections)
    if (id) ids.add(id)
  }
  return ids
}
