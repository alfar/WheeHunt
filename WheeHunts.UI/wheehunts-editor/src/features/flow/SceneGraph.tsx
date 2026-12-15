import { LockClosedIcon } from '@heroicons/react/24/outline'
import type { KeyboardEvent } from 'react'
import type { Connection } from '../../api/types'
import { useT } from '../../i18n/I18n'
import { edgeEnds, layoutScenes, nodeHeight, nodeWidth, type Point } from './layout'

/**
 * What is shown in detail beside the graph. The picture itself only marks scenes and connections. `plan` is the
 * hunt or blueprint itself (its settings) and `rules` is the rules editor; neither has an id of its own.
 */
export type Selection = { kind: 'scene' | 'connection' | 'role' | 'item'; id: string } | { kind: 'plan' | 'rules'; id?: undefined }

interface Props {
  scenes: { id: string; title: string }[]
  connections: Connection[]
  startSceneId: string | null
  selected: Selection | null
  /** Scenes with something to look at: they get an orange dot. */
  issueScenes?: ReadonlySet<string>
  /** While making a connection: the scene it will leave from. */
  connectingFrom?: string | null
  onSelectScene: (sceneId: string) => void
  onSelectConnection: (connectionId: string) => void
}

const shorten = (text: string, max = 20) => (text.length > max ? `${text.slice(0, max - 1)}…` : text)

/** Space or Enter does what a click does, so the graph works without a mouse. */
const onKey = (action: () => void) => (e: KeyboardEvent) => {
  if (e.key === 'Enter' || e.key === ' ') {
    e.preventDefault()
    action()
  }
}

/**
 * The plan as a picture: a box per scene, an arrow per connection. A solid arrow is enforced (the scene can only be
 * entered from here), a dashed one is only a suggestion, and a padlock marks a way that needs a condition. The
 * picture is laid out afresh from the plan every time (see `layoutScenes`), so there is nothing to drag or lose. It
 * only reports what was chosen; what to do with it is up to the page.
 */
export function SceneGraph({ scenes, connections, startSceneId, selected, issueScenes, connectingFrom, onSelectScene, onSelectConnection }: Props) {
  const t = useT()
  const layout = layoutScenes(scenes, connections, startSceneId)
  const titleOf = (id: string) => scenes.find((s) => s.id === id)?.title || t('common.untitled')

  if (scenes.length === 0) return null
  return (
    <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
      <svg width={layout.width} height={layout.height} viewBox={`0 0 ${layout.width} ${layout.height}`} role="group" aria-label={t('flow.graph')}>
        <defs>
          {[['arrow', '#64748b'], ['arrow-selected', '#0f766e'], ['arrow-locked', '#b45309']].map(([id, colour]) => (
            <marker key={id} id={id} viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse">
              <path d="M 0 0 L 10 5 L 0 10 z" fill={colour} />
            </marker>
          ))}
        </defs>

        {connections.map((c) => {
          const from = layout.positions[c.fromSceneId]
          const to = layout.positions[c.toSceneId]
          if (!from || !to) return null
          const isSelected = selected?.kind === 'connection' && selected.id === c.id
          const locked = c.enforced && !!c.unlockWhen
          const { start, end } = apart(edgeEnds(from, to), connections.some((o) => o.fromSceneId === c.toSceneId && o.toSceneId === c.fromSceneId))
          const colour = isSelected ? '#0f766e' : locked ? '#b45309' : '#64748b'
          const middle = { x: (start.x + end.x) / 2, y: (start.y + end.y) / 2 }
          const choose = () => onSelectConnection(c.id)
          return (
            <g
              key={c.id}
              role="button"
              tabIndex={0}
              aria-pressed={isSelected}
              aria-label={t('flow.edge', { from: titleOf(c.fromSceneId), to: titleOf(c.toSceneId) })}
              className="cursor-pointer outline-none focus-visible:[&_line.edge]:stroke-teal-500"
              onClick={choose}
              onKeyDown={onKey(choose)}
            >
              {/* A wide invisible line, so a thin arrow is easy to hit with a finger. */}
              <line x1={start.x} y1={start.y} x2={end.x} y2={end.y} stroke="transparent" strokeWidth={16} />
              <line
                className="edge"
                x1={start.x} y1={start.y} x2={end.x} y2={end.y}
                stroke={colour}
                strokeWidth={isSelected ? 3 : 2}
                strokeDasharray={c.enforced ? undefined : '6 4'}
                markerEnd={`url(#${isSelected ? 'arrow-selected' : locked ? 'arrow-locked' : 'arrow'})`}
              />
              {locked && (
                <>
                  {/* A white disc under the padlock, so the arrow does not run through it. */}
                  <circle cx={middle.x} cy={middle.y} r={9} fill="white" />
                  {/* Heroicons are <svg> elements, so inside the graph's own <svg> one is placed with x, y, width and height. */}
                  <LockClosedIcon x={middle.x - 7} y={middle.y - 7} width={14} height={14} strokeWidth={2} className="pointer-events-none text-slate-700" aria-hidden="true" />
                </>
              )}
            </g>
          )
        })}

        {scenes.map((scene) => {
          const at = layout.positions[scene.id]
          const isSelected = selected?.kind === 'scene' && selected.id === scene.id
          const isSource = connectingFrom === scene.id
          const isStart = scene.id === startSceneId
          const choose = () => onSelectScene(scene.id)
          return (
            <g
              key={scene.id}
              role="button"
              tabIndex={0}
              aria-pressed={isSelected || isSource}
              aria-label={isStart ? t('flow.nodeStart', { title: titleOf(scene.id) }) : t('flow.node', { title: titleOf(scene.id) })}
              className="cursor-pointer outline-none focus-visible:[&_rect]:stroke-teal-500 focus-visible:[&_rect]:stroke-[3px]"
              onClick={choose}
              onKeyDown={onKey(choose)}
            >
              <rect
                x={at.x} y={at.y} width={nodeWidth} height={nodeHeight} rx={8}
                className={isSelected || isSource ? 'fill-teal-50 stroke-teal-600' : 'fill-white stroke-slate-300'}
                strokeWidth={isSelected || isSource ? 3 : 1.5}
                strokeDasharray={isSource ? '5 3' : undefined}
              />
              <text x={at.x + nodeWidth / 2} y={at.y + nodeHeight / 2 + 5} textAnchor="middle" fontSize="14" className="select-none fill-slate-800">
                {shorten(scene.title || t('common.untitled'))}
                <title>{scene.title}</title>
              </text>
              {issueScenes?.has(scene.id) && (
                <g>
                  <title>{t('flow.needsAttention')}</title>
                  <circle cx={at.x + nodeWidth - 11} cy={at.y + 11} r={5} className="fill-amber-600" />
                </g>
              )}
              {isStart && (
                <g aria-hidden="true">
                  <rect x={at.x + 8} y={at.y - 9} width={46} height={16} rx={8} className="fill-teal-700" />
                  <text x={at.x + 31} y={at.y + 3} textAnchor="middle" fontSize="11" className="select-none fill-white">{t('flow.start')}</text>
                </g>
              )}
            </g>
          )
        })}
      </svg>
    </div>
  )
}

/** Two arrows between the same pair of scenes would lie on top of each other, so each is moved a little to the side. */
function apart(ends: { start: Point; end: Point }, hasReverse: boolean): { start: Point; end: Point } {
  if (!hasReverse) return ends
  const dx = ends.end.x - ends.start.x
  const dy = ends.end.y - ends.start.y
  const length = Math.hypot(dx, dy) || 1
  const shift = { x: (-dy / length) * 6, y: (dx / length) * 6 }
  return { start: { x: ends.start.x + shift.x, y: ends.start.y + shift.y }, end: { x: ends.end.x + shift.x, y: ends.end.y + shift.y } }
}
