import { useState } from 'react'
import type { CharacterDefinition, Connection, ItemDefinition, Scene } from '../../api/types'
import { useT, type Translate } from '../../i18n/I18n'
import { Link } from '../../router'
import { buildOutline, type Badge, type OutlineNode } from './outline'
import type { Selection } from './SceneGraph'

interface Props {
  /** Where the plan is edited (`/hunts/<id>` or `/blueprints/<id>`); the scene pages hang under it. */
  basePath: string
  scenes: Pick<Scene, 'id' | 'title' | 'medium'>[]
  connections: Connection[]
  characters: CharacterDefinition[]
  items: ItemDefinition[]
  startSceneId: string | null
  /** What is shown in the panel next to the graph, so the outline can mark it. */
  selected: Selection | null
  open: boolean
  onToggle: () => void
  /** A scene, connection, role or item was chosen: it opens in the panel next to the graph. */
  onSelect: (selection: Selection) => void
  /** The "+" of each group. A connection needs two scenes, so its button is off until the plan has two. */
  onAddScene: () => void
  onAddRole: () => void
  onAddItem: () => void
  onAddConnection: () => void
  canAddConnection: boolean
}

const groups = ['scenes', 'roles', 'items', 'connections'] as const
type Group = (typeof groups)[number]

/**
 * Everything in the plan as one outline in a drawer beside the graph, closed until it is wanted: the scenes, the roles,
 * the items and the connections, each in a group that folds away and has a "+" to make a new one. Under a scene hang
 * the things tied to it (see `buildOutline`). Clicking a name opens that thing in the panel next to the graph, where
 * it is edited.
 */
export function PlanOutline({
  basePath, scenes, connections, characters, items, startSceneId, selected, open, onToggle, onSelect,
  onAddScene, onAddRole, onAddItem, onAddConnection, canAddConnection,
}: Props) {
  const t = useT()
  // The groups start unfolded; the scenes start folded, so the first look is short.
  const [unfolded, setUnfolded] = useState<ReadonlySet<string>>(() => new Set(groups.map((g) => `group:${g}`)))
  const flip = (key: string) => setUnfolded((current) => {
    const next = new Set(current)
    if (!next.delete(key)) next.add(key)
    return next
  })

  const outline = buildOutline({ scenes, connections, characters, items, startSceneId }, t('common.untitled'))
  const total = scenes.length + characters.length + items.length + connections.length

  const go = (node: OutlineNode) => onSelect({ kind: node.kind, id: node.id })
  const isSelected = (node: OutlineNode) => selected?.kind === node.kind && selected.id === node.id
  const add: Record<Group, { run: () => void; enabled: boolean }> = {
    scenes: { run: onAddScene, enabled: true },
    roles: { run: onAddRole, enabled: true },
    items: { run: onAddItem, enabled: true },
    connections: { run: onAddConnection, enabled: canAddConnection },
  }

  return (
    <aside className={`flex shrink-0 flex-col gap-3 ${open ? 'md:w-80' : ''}`}>
      <button
        type="button"
        aria-expanded={open}
        aria-controls="plan-outline"
        onClick={onToggle}
        className="flex items-center justify-between gap-2 rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:border-teal-600"
      >
        <span>{t('outline.title', { count: total })}</span>
        <span aria-hidden="true">{open ? '▾' : '▸'}</span>
      </button>

      {open && (
        <div id="plan-outline" className="flex flex-col gap-3">
          {groups.map((group) => (
            <section key={group} aria-label={t(`outline.group.${group}`)}>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  aria-expanded={unfolded.has(`group:${group}`)}
                  onClick={() => flip(`group:${group}`)}
                  className="flex min-w-0 flex-1 items-center gap-2 rounded px-1 py-1 text-left text-sm font-semibold text-slate-800 hover:bg-slate-100"
                >
                  <span aria-hidden="true" className="w-4 text-xs text-slate-500">{unfolded.has(`group:${group}`) ? '▾' : '▸'}</span>
                  {t(`outline.group.${group}`)}
                  <span className="text-xs font-normal text-slate-500">({outline[group].length})</span>
                </button>
                <button
                  type="button"
                  aria-label={t(`outline.add.${group}`)}
                  title={t(`outline.add.${group}`)}
                  disabled={!add[group].enabled}
                  onClick={add[group].run}
                  className="h-6 w-6 shrink-0 rounded text-base leading-none text-slate-600 hover:bg-slate-200 disabled:text-slate-300 disabled:hover:bg-transparent"
                >
                  <span aria-hidden="true">+</span>
                </button>
              </div>
              {unfolded.has(`group:${group}`) && (
                outline[group].length === 0
                  ? <p className="pl-7 text-sm text-slate-400">{t('outline.none')}</p>
                  : (
                    <ul className="mt-1 flex flex-col gap-0.5">
                      {outline[group].map((node) => (
                        <Row key={node.key} node={node} depth={0} basePath={basePath} unfolded={unfolded} flip={flip} go={go} isSelected={isSelected} t={t} />
                      ))}
                    </ul>
                  )
              )}
            </section>
          ))}
        </div>
      )}
    </aside>
  )
}

interface RowProps {
  node: OutlineNode
  depth: number
  basePath: string
  unfolded: ReadonlySet<string>
  flip: (key: string) => void
  go: (node: OutlineNode) => void
  isSelected: (node: OutlineNode) => boolean
  t: Translate
}

function Row({ node, depth, basePath, unfolded, flip, go, isSelected, t }: RowProps) {
  const hasChildren = node.children.length > 0
  const isOpen = unfolded.has(node.key)
  const name = node.label

  return (
    <li>
      <div className="flex items-center gap-1 rounded hover:bg-slate-50" style={{ paddingLeft: 8 + depth * 16 }}>
        {hasChildren ? (
          <button
            type="button"
            aria-expanded={isOpen}
            aria-label={t(isOpen ? 'outline.fold' : 'outline.unfold', { name })}
            onClick={() => flip(node.key)}
            className="w-5 shrink-0 rounded text-xs text-slate-500 hover:bg-slate-200"
          >
            <span aria-hidden="true">{isOpen ? '▾' : '▸'}</span>
          </button>
        ) : <span className="w-5 shrink-0" />}

        <button
          type="button"
          aria-pressed={isSelected(node)}
          onClick={() => go(node)}
          className="flex min-w-0 flex-1 items-center gap-2 py-1 text-left text-sm hover:text-teal-700 aria-pressed:font-semibold aria-pressed:text-teal-800"
        >
          <Glyph node={node} depth={depth} />
          <span className="truncate">{name}</span>
          {node.badges.map((badge, i) => (
            <span key={i} className="shrink-0 rounded bg-slate-100 px-1.5 py-0.5 text-xs font-normal text-slate-600">{badgeText(badge, t)}</span>
          ))}
        </button>

        {node.kind === 'scene' && (
          <Link to={`${basePath}/scenes/${node.id}`} className="shrink-0 pr-1 text-xs text-teal-700 hover:underline" aria-label={t('flow.list.open', { title: name })}>
            {t('common.open')}
          </Link>
        )}
      </div>

      {hasChildren && isOpen && (
        <ul className="flex flex-col gap-0.5">
          {node.children.map((child) => (
            <Row key={child.key} node={child} depth={depth + 1} basePath={basePath} unfolded={unfolded} flip={flip} go={go} isSelected={isSelected} t={t} />
          ))}
        </ul>
      )}
    </li>
  )
}

/** A small mark for what kind of thing a row is, so rows under a scene can be told apart at a glance. */
function Glyph({ node, depth }: { node: OutlineNode; depth: number }) {
  const mark = node.kind === 'role' ? '👤' : node.kind === 'item' ? '◆' : node.kind === 'connection' && depth > 0 ? '→' : null
  return mark ? <span aria-hidden="true" className="w-4 shrink-0 text-center text-xs text-slate-500">{mark}</span> : null
}

function badgeText(badge: Badge, t: Translate): string {
  switch (badge.kind) {
    case 'start': return t('flow.start')
    case 'enforced': return t('flow.enforced.short')
    case 'locked': return `🔒 ${t('flow.locked')}`
    case 'count': return `×${badge.count}`
  }
}
