import { ArrowDownIcon, ArrowUpIcon, DocumentDuplicateIcon, XMarkIcon } from '@heroicons/react/24/outline'
import { useState, type MouseEvent, type ReactNode } from 'react'
import { BlockRenderer, type BlockView } from 'wheehunts-blocks'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Block, Condition } from '../../api/types'
import { Dialog } from '../../components/Dialog'
import { Button, Card, ErrorBanner } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { addBlock, chainTo, duplicateBlock, maxDepth, removeBlock, shiftBlock, updateBlock, type Placement } from '../blocks/blockTree'
import { blockTypes, findBlockType, newBlock } from '../blocks/blockTypes'
import { ConfigForm } from '../blocks/ConfigForm'
import { toBlockView, type PreviewContext } from '../blocks/previewView'
import { noRefs, type PlanRefs } from '../rules/refs'
import { MoveToSelect, VisibleWhenEditor } from './BlockListEditor'

interface Props {
  blocks: Block[]
  onChange: (blocks: Block[]) => void
  /** The block types that can be added. */
  allowedTypes: string[]
  /** A save error; when its path points at a block (`$[1].text`), the message shows on that block's panel. */
  error?: ApiError | null
  refs?: PlanRefs
  flags?: string[]
  /** A block to have open when the view appears, for a link from the to-do list. */
  focusBlockId?: string | null
}

/**
 * The scene as the phone draws it, with its blocks to click. Clicking a block (or the gap between the blocks inside
 * a container, which picks the container) opens its settings on the right: first its parents, from the outside in,
 * then the block itself, so a container with no settings of its own, such as the columns, is easy to reach.
 */
export function SceneBlocksView({ blocks, onChange, allowedTypes, error, refs, flags, focusBlockId }: Props) {
  const t = useT()
  const [selectedId, setSelectedId] = useState<string | null>(focusBlockId ?? null)

  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,28rem)_minmax(0,1fr)]">
      <div className="flex flex-col gap-3">
        <ScenePreview blocks={blocks} selectedId={selectedId} onSelect={setSelectedId} refs={refs} />
        <AddBlock
          label={t('scene.blocks.add')}
          types={allowedTypes}
          onAdd={(type) => { const block = newBlock(type); onChange(addBlock(blocks, null, 'top', block)); setSelectedId(block.id) }}
        />
      </div>

      <aside className="flex flex-col gap-3 lg:sticky lg:top-20 lg:max-h-[calc(100vh-6rem)] lg:self-start lg:overflow-y-auto">
        <BlockPanels blocks={blocks} onChange={onChange} selectedId={selectedId} onSelect={setSelectedId} allowedTypes={allowedTypes} error={error} refs={refs} flags={flags} />
      </aside>
    </div>
  )
}

/** The scene as the phone draws it. A click picks the block under it (or the container, between the blocks inside one). */
export function ScenePreview({ blocks, selectedId, onSelect, refs, className = '' }: {
  blocks: Block[]
  selectedId: string | null
  onSelect: (id: string) => void
  refs?: PlanRefs
  className?: string
}) {
  const api = useApi()
  const t = useT()

  const context: PreviewContext = {
    mediaUrl: (id) => api.mediaUrl(id, 'display'),
    refs: refs ?? noRefs,
    sampleRole: (n) => t('scene.preview.sampleRole', { n }),
  }

  // Every drawn block gets a wrapper that says which block it is. The click is read once, at the top (below), so
  // the controls inside a puzzle never act: this is a picture of the scene, not a game.
  const wrap = (block: BlockView, node: ReactNode) => (
    <div
      data-block-id={block.id}
      className={`cursor-pointer rounded-md ${block.id === selectedId ? 'ring-2 ring-teal-600 ring-offset-2' : 'hover:ring-1 hover:ring-slate-400 hover:ring-offset-2'}`}
    >
      {node}
    </div>
  )

  const pick = (e: MouseEvent<HTMLDivElement>) => {
    e.preventDefault()
    e.stopPropagation()
    const id = (e.target as HTMLElement).closest<HTMLElement>('[data-block-id]')?.dataset.blockId
    if (id) onSelect(id)
  }

  return (
    <div
      onMouseDownCapture={(e) => e.preventDefault()}
      onClickCapture={pick}
      onSubmitCapture={(e) => e.preventDefault()}
      // Controls get no pointer events, so a click on a puzzle's button (even a disabled one, which browsers do not
      // report) lands on the block around it.
      className={`flex flex-col gap-4 rounded-xl bg-slate-50 p-4 ring-1 ring-slate-300 [&_:is(button,input,textarea,select,label)]:pointer-events-none ${className}`}
    >
      {blocks.length === 0 && <p className="text-sm text-slate-500">{t('scene.noBlocks')}</p>}
      {blocks.map((block) => (
        <BlockRenderer key={block.id} block={toBlockView(block, context)} onAttempt={async () => null} attemptChild={async () => null} wrap={wrap} />
      ))}
    </div>
  )
}

/** The settings of the picked block: its parents from the outside in, then the block itself. */
export function BlockPanels({ blocks, onChange, selectedId, onSelect, allowedTypes, error, refs, flags, empty, blockExtra, blockForm }: {
  blocks: Block[]
  onChange: (blocks: Block[]) => void
  selectedId: string | null
  onSelect: (id: string | null) => void
  allowedTypes: string[]
  error?: ApiError | null
  refs?: PlanRefs
  flags?: string[]
  /** Shown when no block is picked. */
  empty?: ReactNode
  /** Extra content under the settings of a block, such as a button that belongs to one block type. */
  blockExtra?: (block: Block) => ReactNode
  /** The settings of a block type that has a form of its own (a chess board, a cipher), given the way to save the new config; null for any other. */
  blockForm?: (block: Block, setConfig: (config: Record<string, unknown>) => void) => ReactNode
}) {
  const t = useT()
  const chain = selectedId ? chainTo(blocks, selectedId) : null

  // The path of the list each block of the chain is in, to find the server's error for it (`$[0].children.left`).
  const listPaths: string[] = []
  chain?.forEach((p, i) => listPaths.push(i === 0 ? '$' : `${listPaths[i - 1]}[${chain[i - 1].index}].children.${p.area}`))

  const addTo = (parentId: string, area: string, type: string) => {
    const block = newBlock(type)
    onChange(addBlock(blocks, parentId, area, block))
    onSelect(block.id)
  }

  const remove = (p: Placement) => {
    onChange(removeBlock(blocks, p.block.id))
    onSelect(p.parent?.id ?? null)
  }

  const duplicate = (p: Placement) => {
    const { root, copyId } = duplicateBlock(blocks, p.block.id)
    onChange(root)
    if (copyId) onSelect(copyId)
  }

  return (
    <>
      {!chain && (empty ?? <p className="rounded-lg border border-dashed border-slate-300 p-4 text-sm text-slate-500">{t('scene.preview.pick')}</p>)}
      {chain?.map((p, i) => (
        <BlockPanel
          key={p.block.id}
          placement={p}
          depth={i + 1}
          selected={i === chain.length - 1}
          root={blocks}
          onChange={onChange}
          onSelect={onSelect}
          onAdd={addTo}
          onRemove={() => remove(p)}
          onDuplicate={() => duplicate(p)}
          allowedTypes={allowedTypes}
          error={error && error.blockIndexIn(listPaths[i]) === p.index ? error : null}
          refs={refs}
          flags={flags}
          extra={(
            <>
              {blockForm?.(p.block, (config) => onChange(updateBlock(blocks, p.block.id, (b) => ({ ...b, config }))))}
              {blockExtra?.(p.block)}
            </>
          )}
        />
      ))}
    </>
  )
}

/** What to call a block in a list: its kind, with the start of what it says when it says something. */
export function blockLabel(block: { type: string; config: Record<string, unknown> }, t: ReturnType<typeof useT>): string {
  const info = findBlockType(block.type)
  const kind = info ? t(info.label) : block.type
  const text = [block.config.text, block.config.prompt, block.config.title].find((v): v is string => typeof v === 'string' && v.trim() !== '')
  return text ? `${kind}: ${text.slice(0, 24)}` : kind
}

/** A button that opens the palette of block types to add; the chosen type is handed to `onAdd`. */
function AddBlock({ label, title = label, types, onAdd }: { label: string; title?: string; types: string[]; onAdd: (type: string) => void }) {
  const t = useT()
  const [open, setOpen] = useState(false)
  return (
    <>
      <Button className="self-start" onClick={() => setOpen(true)}>+ {label}</Button>
      <Dialog open={open} onClose={() => setOpen(false)} title={title}>
        <div className="grid grid-cols-2 gap-2">
          {blockTypes.filter((b) => types.includes(b.type)).map((b) => (
            <Button key={b.type} onClick={() => { setOpen(false); onAdd(b.type) }}>{t(b.label)}</Button>
          ))}
        </div>
      </Dialog>
    </>
  )
}

/** The settings of one block: what the block card of the list view has, for a block picked in the preview. */
function BlockPanel({ placement, depth, selected, root, onChange, onSelect, onAdd, onRemove, onDuplicate, allowedTypes, error, refs, flags, extra }: {
  placement: Placement
  /** How many levels down the block is (a top-level block is level 1). */
  depth: number
  /** The block that was clicked, as opposed to one of its parents. */
  selected: boolean
  root: Block[]
  onChange: (root: Block[]) => void
  onSelect: (id: string) => void
  onAdd: (parentId: string, area: string, type: string) => void
  onRemove: () => void
  onDuplicate: () => void
  allowedTypes: string[]
  error: ApiError | null
  refs?: PlanRefs
  flags?: string[]
  extra?: ReactNode
}) {
  const t = useT()
  const { block, index, siblings } = placement
  const info = findBlockType(block.type)
  const replace = (next: Block) => onChange(updateBlock(root, block.id, () => next))

  return (
    <Card className={`flex flex-col gap-3 ${selected ? 'border-teal-600 ring-1 ring-teal-600' : ''}`}>
      {/* The panels of the parents of the picked block are shown too; the tour points at the picked block's own. */}
      <div data-tour={selected ? 'panel-block-header' : undefined} className="flex items-center justify-between gap-2">
        <button
          type="button"
          disabled={selected}
          onClick={() => onSelect(block.id)}
          className="text-left text-sm font-semibold text-slate-700 enabled:hover:underline"
        >
          {info ? t(info.label) : block.type}
          {info?.interactive && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-xs font-medium text-teal-800">{t('block.puzzle')}</span>}
        </button>
        <div className="flex gap-1">
          <Button variant="ghost" onClick={() => onChange(shiftBlock(root, block.id, -1))} disabled={index === 0} aria-label={t('common.moveUp')}><ArrowUpIcon className="size-4" aria-hidden="true" /></Button>
          <Button variant="ghost" onClick={() => onChange(shiftBlock(root, block.id, 1))} disabled={index === siblings.length - 1} aria-label={t('common.moveDown')}><ArrowDownIcon className="size-4" aria-hidden="true" /></Button>
          <Button variant="ghost" onClick={onDuplicate} aria-label={t('common.duplicate')}><DocumentDuplicateIcon className="size-4" aria-hidden="true" /></Button>
          <Button variant="ghost" onClick={onRemove} aria-label={t('common.delete')}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
        </div>
      </div>

      {info?.interactive && <p className="font-mono text-xs text-slate-500">{t('block.id', { id: block.id })}</p>}

      <MoveToSelect root={root} block={block} onChange={onChange} />

      {!info && <p className="rounded bg-slate-50 p-2 text-sm text-slate-600">{t('block.unknown', { type: block.type })}</p>}
      {info && info.fields.length > 0 && (
        <div data-tour={selected ? 'panel-block-fields' : undefined}>
          <ConfigForm fields={info.fields} config={block.config} onChange={(config) => replace({ ...block, config })} />
        </div>
      )}

      {extra}

      {refs && (
        <div data-tour={selected ? 'panel-block-visible' : undefined}>
          <VisibleWhenEditor
            condition={block.visibleWhen as Condition | null | undefined}
            refs={refs}
            flags={flags}
            onChange={(condition) => {
              const { visibleWhen: _removed, ...rest } = block
              replace(condition ? { ...rest, visibleWhen: condition } : rest)
            }}
          />
        </div>
      )}

      {info?.areas && (
        depth >= maxDepth
          ? <p className="text-sm text-slate-500">{t('block.area.maxDepth')}</p>
          : info.areas.map((area, areaIndex) => (
            <section key={area.name} aria-label={t(area.label)} data-tour={selected && areaIndex === 0 ? 'panel-block-areas' : undefined} className="flex flex-col gap-1 rounded-md border border-dashed border-slate-300 p-2">
              <h4 className="text-xs font-semibold uppercase tracking-wide text-slate-500">{t(area.label)}</h4>
              {(block.children?.[area.name] ?? []).length === 0 && <p className="text-sm text-slate-400">{t('block.area.empty')}</p>}
              {(block.children?.[area.name] ?? []).map((child) => (
                <button
                  key={child.id}
                  type="button"
                  onClick={() => onSelect(child.id)}
                  className="truncate rounded px-2 py-1 text-left text-sm text-slate-800 hover:bg-slate-100"
                >
                  {blockLabel(child, t)}
                </button>
              ))}
              <AddBlock
                label={t('scene.blocks.add')}
                title={t('scene.blocks.addTo', { area: t(area.label) })}
                types={allowedTypes.filter((type) => !info.cannotHold?.includes(type))}
                onAdd={(type) => onAdd(block.id, area.name, type)}
              />
            </section>
          ))
      )}

      {error && <ErrorBanner error={error} />}
    </Card>
  )
}
