export const nodeWidth = 152
export const nodeHeight = 44
const gapX = 72
const gapY = 28
const margin = 16

export interface Point {
  x: number
  y: number
}

export interface Layout {
  /** The top-left corner of each scene's box, by scene id. */
  positions: Record<string, Point>
  width: number
  height: number
}

/**
 * Places scenes in columns by how many connections it takes to get to them, so a hunt reads left to right. The scenes
 * the start scene leads to come first. Scenes it cannot reach on its own form groups of their own (each group is
 * what one scene leads to, in the order the scenes are listed), and every group goes below the one before, starting
 * again at the left. The same plan always gives the same picture: nothing is stored, so there is no position to lose
 * and nothing to move by accident.
 */
export function layoutScenes(
  scenes: { id: string }[],
  connections: { fromSceneId: string; toSceneId: string }[],
  startSceneId: string | null,
): Layout {
  const known = new Set(scenes.map((s) => s.id))
  const next = new Map<string, string[]>()
  for (const c of connections) {
    if (!known.has(c.fromSceneId) || !known.has(c.toSceneId)) continue
    next.set(c.fromSceneId, [...(next.get(c.fromSceneId) ?? []), c.toSceneId])
  }

  // Each scene gets the group it belongs to and its column in that group.
  const placed = new Map<string, { group: number; column: number }>()
  let groups = 0
  const visit = (seed: string) => {
    const group = groups++
    placed.set(seed, { group, column: 0 })
    const queue = [seed]
    while (queue.length > 0) {
      const scene = queue.shift()!
      for (const target of next.get(scene) ?? []) {
        if (!placed.has(target)) {
          placed.set(target, { group, column: placed.get(scene)!.column + 1 })
          queue.push(target)
        }
      }
    }
  }

  if (startSceneId && known.has(startSceneId)) visit(startSceneId)
  for (const scene of scenes) {
    if (!placed.has(scene.id)) visit(scene.id)
  }

  // A group is as tall as its fullest column, and starts below the group before it.
  const rowsUsed = new Map<string, number>() // `${group}/${column}` -> rows so far
  const groupHeight = new Map<number, number>()
  const rowInGroup = new Map<string, number>()
  for (const scene of scenes) {
    const { group, column } = placed.get(scene.id)!
    const key = `${group}/${column}`
    const row = rowsUsed.get(key) ?? 0
    rowsUsed.set(key, row + 1)
    rowInGroup.set(scene.id, row)
    groupHeight.set(group, Math.max(groupHeight.get(group) ?? 0, row + 1))
  }

  const groupTop = new Map<number, number>()
  let rowsAbove = 0
  for (let group = 0; group < groups; group++) {
    groupTop.set(group, rowsAbove)
    rowsAbove += groupHeight.get(group) ?? 0
  }

  const positions: Record<string, Point> = {}
  let columns = 0
  for (const scene of scenes) {
    const { group, column } = placed.get(scene.id)!
    const row = groupTop.get(group)! + rowInGroup.get(scene.id)!
    positions[scene.id] = { x: margin + column * (nodeWidth + gapX), y: margin + row * (nodeHeight + gapY) }
    columns = Math.max(columns, column + 1)
  }

  return {
    positions,
    width: margin * 2 + columns * nodeWidth + Math.max(0, columns - 1) * gapX,
    height: margin * 2 + rowsAbove * nodeHeight + Math.max(0, rowsAbove - 1) * gapY,
  }
}

/** Where a straight line from the middle of one box to the middle of another leaves the first box. */
export function edgeEnds(from: Point, to: Point): { start: Point; end: Point } {
  const a = { x: from.x + nodeWidth / 2, y: from.y + nodeHeight / 2 }
  const b = { x: to.x + nodeWidth / 2, y: to.y + nodeHeight / 2 }
  return { start: clip(a, b), end: clip(b, a) }
}

/** The point where the line from `centre` towards `towards` crosses the border of the box around `centre`. */
function clip(centre: Point, towards: Point): Point {
  const dx = towards.x - centre.x
  const dy = towards.y - centre.y
  if (dx === 0 && dy === 0) return centre
  const scale = Math.min(
    dx === 0 ? Infinity : nodeWidth / 2 / Math.abs(dx),
    dy === 0 ? Infinity : nodeHeight / 2 / Math.abs(dy),
  )
  return { x: centre.x + dx * scale, y: centre.y + dy * scale }
}
