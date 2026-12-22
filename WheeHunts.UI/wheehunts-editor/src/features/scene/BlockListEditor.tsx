import { ArrowDownIcon, ArrowUpIcon, DocumentDuplicateIcon, XMarkIcon } from '@heroicons/react/24/outline'
import { useState, type ReactNode } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Block, Condition } from '../../api/types'
import { Button, Card, ErrorBanner, Select } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { cloneBlock, destinationKey, destinationsFor, maxDepth, moveBlock, type Destination } from '../blocks/blockTree'
import { blockTypes, findBlockType, newBlock } from '../blocks/blockTypes'
import { ConfigForm } from '../blocks/ConfigForm'
import { ConditionEditor } from '../rules/ConditionEditor'
import { readCondition } from '../rules/conditions'
import { describeCondition } from '../rules/describe'
import type { PlanRefs } from '../rules/refs'

/** What a scene's blocks and a scene's setup blocks have in common. */
export interface BlockLike {
  id: string
  type: string
  config: Record<string, unknown>
  children?: Record<string, Block[]>
}

interface Props<T extends BlockLike> {
  items: T[]
  onChange: (items: T[]) => void
  /** The block types that can be added. */
  allowedTypes: string[]
  create: (type: string) => T
  /** More controls for one item, such as the section of a setup block. */
  extra?: (item: T, replace: (item: T) => void) => ReactNode
  /** Shown when the list is empty. */
  emptyText?: string
  /** A save error; when its path points at an item (`$[1].text`), the message shows on that item. */
  error?: ApiError | null
  /** For a list inside a container: the path of this list (`$[0].children.left`), to find its errors. */
  path?: string
  /** For a list inside a container: how deep it is (a top-level list is level 1). */
  depth?: number
  /**
   * Set for the lists that can have containers: the whole tree of the scene, and how to replace it. It is what lets
   * a block move into or out of a container wherever it sits.
   */
  tree?: { root: Block[]; onChange: (root: Block[]) => void }
  /**
   * Set for the player blocks (not setup blocks, which have no game state to test): what a condition can point at.
   * Each block then gets a "Show only when" section. Containers pass it on to the lists inside them.
   */
  refs?: PlanRefs
  /** Flag names the plan already uses, offered while typing one in a condition. */
  flags?: string[]
}

/**
 * Adds, edits, reorders and removes blocks. Shared by a scene's player blocks and its setup blocks. A container
 * block shows one list per area, and so on down to the level the server allows.
 */
export function BlockListEditor<T extends BlockLike>({
  items, onChange, allowedTypes, create, extra, emptyText, error, path = '$', depth = 1, tree, refs, flags,
}: Props<T>) {
  const t = useT()

  const replace = (index: number, item: T) => onChange(items.map((b, i) => (i === index ? item : b)))
  const remove = (index: number) => onChange(items.filter((_, i) => i !== index))
  const duplicate = (index: number) => onChange([...items.slice(0, index + 1), cloneBlock(items[index]), ...items.slice(index + 1)])
  const move = (index: number, by: -1 | 1) => {
    const target = index + by
    if (target < 0 || target >= items.length) return
    const next = [...items]
    ;[next[index], next[target]] = [next[target], next[index]]
    onChange(next)
  }
  const errorIndex = error?.blockIndexIn(path) ?? null

  return (
    <div className="flex flex-col gap-3">
      {items.length === 0 && <p className="text-sm text-slate-500">{emptyText ?? t('scene.noBlocks')}</p>}

      {items.map((item, index) => {
        const info = findBlockType(item.type)
        return (
          <Card key={item.id} className="flex flex-col gap-3">
            <div className="flex items-center justify-between">
              <span className="text-sm font-semibold text-slate-700">
                {info ? t(info.label) : item.type}
                {info?.interactive && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-xs font-medium text-teal-800">{t('block.puzzle')}</span>}
              </span>
              <div className="flex gap-1">
                <Button variant="ghost" onClick={() => move(index, -1)} disabled={index === 0} aria-label={t('common.moveUp')}><ArrowUpIcon className="size-4" aria-hidden="true" /></Button>
                <Button variant="ghost" onClick={() => move(index, 1)} disabled={index === items.length - 1} aria-label={t('common.moveDown')}><ArrowDownIcon className="size-4" aria-hidden="true" /></Button>
                <Button variant="ghost" onClick={() => duplicate(index)} aria-label={t('common.duplicate')}><DocumentDuplicateIcon className="size-4" aria-hidden="true" /></Button>
                <Button variant="ghost" onClick={() => remove(index)} aria-label={t('common.delete')}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
              </div>
            </div>

            {/* The id is what rules and locks store. The rules editor picks puzzles by name, but it is shown here too. */}
            {info?.interactive && <p className="font-mono text-xs text-slate-500">{t('block.id', { id: item.id })}</p>}

            {extra?.(item, (next) => replace(index, next))}

            {tree && <MoveToSelect root={tree.root} block={item} onChange={tree.onChange} />}

            {!info && <p className="rounded bg-slate-50 p-2 text-sm text-slate-600">{t('block.unknown', { type: item.type })}</p>}
            {info && info.fields.length > 0 && (
              <ConfigForm fields={info.fields} config={item.config} onChange={(config) => replace(index, { ...item, config })} />
            )}

            {refs && (
              <VisibleWhenEditor
                condition={(item as BlockLike & { visibleWhen?: unknown }).visibleWhen as Condition | null | undefined}
                refs={refs}
                flags={flags}
                onChange={(condition) => {
                  const { visibleWhen: _removed, ...rest } = item as T & { visibleWhen?: unknown }
                  replace(index, (condition ? { ...rest, visibleWhen: condition } : rest) as T)
                }}
              />
            )}

            {info?.areas && tree && (
              depth >= maxDepth
                ? <p className="text-sm text-slate-500">{t('block.area.maxDepth')}</p>
                : info.areas.map((area) => (
                  <fieldset key={area.name} className="flex flex-col gap-2 rounded-lg border border-dashed border-slate-300 p-3">
                    <legend className="px-1 text-xs font-semibold uppercase tracking-wide text-slate-500">{t(area.label)}</legend>
                    <BlockListEditor<Block>
                      items={item.children?.[area.name] ?? []}
                      onChange={(list) => replace(index, { ...item, children: { ...item.children, [area.name]: list } })}
                      allowedTypes={allowedTypes.filter((type) => !info.cannotHold?.includes(type))}
                      create={newBlock}
                      emptyText={t('block.area.empty')}
                      error={error}
                      path={`${path}[${index}].children.${area.name}`}
                      depth={depth + 1}
                      tree={tree}
                      refs={refs}
                      flags={flags}
                    />
                  </fieldset>
                ))
            )}

            {errorIndex === index && error && <ErrorBanner error={error} />}
          </Card>
        )
      })}

      <div className="flex flex-wrap gap-2">
        {blockTypes.filter((b) => allowedTypes.includes(b.type)).map((b) => (
          <Button key={b.type} onClick={() => onChange([...items, create(b.type)])}>+ {t(b.label)}</Button>
        ))}
      </div>
    </div>
  )
}

/** The "Show only when" part of a block card: closed while there is no condition, open when there is one. */
export function VisibleWhenEditor({ condition, refs, flags, onChange }: {
  condition: Condition | null | undefined
  refs: PlanRefs
  flags?: string[]
  onChange: (condition: Condition | null) => void
}) {
  const t = useT()
  // The sentence says what the condition is; clicking it opens the builder. Nothing is set until a condition is added.
  const [editing, setEditing] = useState(false)
  const open = editing || !!condition && readCondition(condition) === null
  return (
    <div className="flex flex-col gap-2 rounded-md border border-slate-200 p-2">
      <span className="text-sm font-medium text-slate-700">{t('block.showWhen')}</span>
      <p className="text-xs text-slate-500">{t('block.showWhen.help')}</p>
      {/* One or the other: the sentence, or the builder that changes it. */}
      {open ? (
        <>
          <ConditionEditor label={t('block.showWhen')} hideLabel startWithPart value={condition} onChange={onChange} refs={refs} flags={flags} />
          {editing && <div><Button variant="ghost" onClick={() => setEditing(false)}>{t('condition.done')}</Button></div>}
        </>
      ) : condition ? (
        <div className="flex items-start gap-1">
          <button
            type="button"
            aria-label={t('condition.edit')}
            onClick={() => setEditing(true)}
            className="flex-1 rounded-md bg-amber-50 px-2 py-1.5 text-left text-sm text-amber-900 hover:bg-amber-100"
          >
            {describeCondition(condition, refs, t)}
          </button>
          <Button variant="ghost" aria-label={t('condition.remove')} onClick={() => onChange(null)}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
        </div>
      ) : (
        <>
          <p className="text-sm text-slate-600">{t('condition.say.none')}</p>
          <Button variant="secondary" onClick={() => setEditing(true)}>{t('condition.add')}</Button>
        </>
      )}
    </div>
  )
}

/** "Move to": the other places in the scene a block may go (the top level, or an area of a container). Nothing when there is none. */
export function MoveToSelect({ root, block, onChange, destinations: given, describe, move = moveBlock }: {
  root: Block[]
  block: Block
  onChange: (root: Block[]) => void
  /** The places to offer, when not every container area of the tree (a handout has stricter rules). */
  destinations?: Destination[]
  /** Words for a place, when the default (container and area) does not fit. */
  describe?: (d: Destination) => string
  move?: (root: Block[], blockId: string, to: Pick<Destination, 'parentId' | 'area'>) => Block[]
}) {
  const t = useT()
  const destinations = given ?? destinationsFor(root, block.id)
  if (destinations.length === 0) return null
  return (
    <Select
      label={t('block.moveTo')}
      value=""
      onChange={(e) => {
        const to = destinations.find((d) => destinationKey(d) === e.target.value)
        if (to) onChange(move(root, block.id, to))
      }}
    >
      <option value="" />
      {destinations.map((d) => (
        <option key={destinationKey(d)} value={destinationKey(d)}>
          {describe ? describe(d) : d.parent
            ? t('block.moveTo.in', {
              container: containerName(d.parent),
              area: t(findBlockType(d.parent.type)?.areas?.find((a) => a.name === d.area)?.label ?? 'block.area.default'),
            })
            : t('block.moveTo.top')}
        </option>
      ))}
    </Select>
  )
}

/** What to call a container in a list of places to move to: its title, or else its kind. */
const containerName = (block: Block): string => {
  const title = block.config.title
  return typeof title === 'string' && title !== '' ? title : block.type
}
