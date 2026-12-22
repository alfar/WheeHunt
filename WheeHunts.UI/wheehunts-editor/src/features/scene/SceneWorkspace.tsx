import { useState, type ReactNode } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Block, Plan, SceneMedium, SetupBlock, SetupSection } from '../../api/types'
import { Button, Card, ErrorBanner, Select, TextArea, TextInput } from '../../components/ui'
import { Dialog } from '../../components/Dialog'
import { useT } from '../../i18n/I18n'
import { Link } from '../../router'
import { addBlock, type Destination } from '../blocks/blockTree'
import { blockTypes, findBlockType, handoutOnlyTypes, newBlock, playerBlockTypes, setupBlockTypes } from '../blocks/blockTypes'
import { ConfigForm } from '../blocks/ConfigForm'
import { planPath } from '../plans/usePlan'
import { Tour, TourButton } from '../tour/Tour'
import type { PlanRefs } from '../rules/refs'
import { ChessDiagramForm } from '../chess/ChessDiagramForm'
import { CipherForm } from '../ciphers/CipherForm'
import { CoordinateGridForm } from '../grid/CoordinateGridForm'
import { LetterGridForm } from '../letters/LetterGridForm'
import { letterGridConfig, makeGrid } from '../letters/model'
import { cipherConfig, defaultAlphabet, newCipher } from '../ciphers/tables'
import { QrPiecesForm } from './QrPiecesForm'
import { addSetupChild, ancestorTypes, areasOf, findSetup, duplicateSetup, flattenSetup, handoutOf, isTopLevel, moveSetup, removeSetup, setupDestinations, updateSetup } from './setupTree'
import { HandoutPreview } from './HandoutPreview'
import { handoutSolution } from './handoutSolution'
import type { SceneDraft } from './SceneEditor'
import { BlockPanels, ScenePreview, blockLabel } from './SceneBlocksView'
import { MoveToSelect } from './BlockListEditor'
import { DocumentDuplicateIcon, EyeIcon, XMarkIcon } from '@heroicons/react/24/outline'

type Picked = { kind: 'details' } | { kind: 'block'; id: string } | { kind: 'setup'; id: string }

const sections: SetupSection[] = ['setup', 'runbook', 'reset', 'handout']
const playerTypes = playerBlockTypes

interface Props {
  plan: Plan
  sceneId: string
  draft: SceneDraft
  onChange: (draft: SceneDraft) => void
  error?: ApiError | null
  refs: PlanRefs
  flags?: string[]
  /** A block to have picked when the page opens (the to-do list links to the block that is empty). */
  focusBlockId?: string | null
  /** Under the details form: the delete control (and a note about the last merge), which belong to the scene rather than to the draft. */
  detailsFooter?: ReactNode
  /** Opens the catalogue to merge a blueprint's scene into this one. Without it the tree has no such button. */
  onMerge?: () => void
}

/**
 * The scene content editor: what the scene holds as a tree on the left, the scene as a phone draws it in the middle,
 * and the settings of whatever is picked on the right. The pure part (no loading or saving), so it can be tried in Storybook.
 */
export function SceneWorkspace({ plan, sceneId, draft, onChange, error, refs, flags, focusBlockId, detailsFooter, onMerge }: Props) {
  const t = useT()
  // A link from the to-do list names a block: one of the players' blocks, or one of the parent's own steps.
  const [picked, setPicked] = useState<Picked>(() =>
    !focusBlockId ? { kind: 'details' }
      : draft.setupBlocks.some((b) => b.id === focusBlockId) ? { kind: 'setup', id: focusBlockId }
        : { kind: 'block', id: focusBlockId })
  // What the palette adds: a block for the players, or a step of the given kind.
  // With a `parent`, the step goes into one column of that columns block.
  const [palette, setPalette] = useState<null | 'blocks' | { section: SetupSection; parent?: { id: string; area: string } }>(null)
  const set = (patch: Partial<SceneDraft>) => onChange({ ...draft, ...patch })
  const aboutSetup = error?.source === 'setup'

  const blockId = picked.kind === 'block' ? picked.id : null
  // The handout the picked step is on, if it is in the handout section.
  const pickedHandout = picked.kind === 'setup' ? handoutOf(draft.setupBlocks, picked.id) : undefined
  const pickBlock = (id: string | null) => setPicked(id ? { kind: 'block', id } : { kind: 'details' })

  const addPlayerBlock = (type: string) => {
    const block = newBlock(type)
    // A cipher starts with the letters of the hunt's language, as it does on a handout.
    if (type === 'cipher') block.config = cipherConfig(newCipher(plan.language ?? 'da'))
    set({ blocks: addBlock(draft.blocks, null, 'top', block) })
    setPicked({ kind: 'block', id: block.id })
    setPalette(null)
  }
  const addSetupBlock = (type: string, section: SetupSection, parent?: { id: string; area: string }) => {
    const { id, config } = newBlock(type)
    // A cipher starts with the letters of the hunt's language.
    // A box on a handout is most often a part to cut out.
    const start = type === 'cipher'
      ? cipherConfig(newCipher(plan.language ?? 'da'))
      : type === 'letter-grid' ? letterGridConfig(makeGrid('', 6, 6, 'cutout', plan.language ?? 'da'))
        : type === 'box' ? { ...config, style: 'cut' } : config
    const block: SetupBlock = { id, section, type, config: start }
    set({ setupBlocks: parent ? addSetupChild(draft.setupBlocks, parent.id, parent.area, block) : [...draft.setupBlocks, block] })
    setPicked({ kind: 'setup', id })
    setPalette(null)
  }

  const hasMorseChart = flattenSetup(draft.setupBlocks).some((b) => b.type === 'cipher' && b.section === 'handout' && b.config.cipher === 'morse')
  /** Adds the Morse chart (key only) to this scene's handouts, so the lamp's message can be decoded. */
  const addMorseChart = () => {
    const id = `cipher-${crypto.randomUUID().slice(0, 8)}`
    const config = cipherConfig({ ...newCipher(plan.language ?? 'da'), cipher: 'morse', alphabet: defaultAlphabet('morse', plan.language ?? 'da'), showMessage: false })
    // The chart is a page of its own: a handout holding it.
    const chart: SetupBlock = { id, section: 'handout', type: 'cipher', config }
    const page: SetupBlock = { id: `handout-${crypto.randomUUID().slice(0, 8)}`, section: 'handout', type: 'handout', config: {}, children: { default: [chart] } }
    set({ setupBlocks: [...draft.setupBlocks, page] })
  }

  const roles = plan.characters.filter((r) => r.startScene === sceneId)
  const items = plan.items.filter((i) => (i.start ?? []).some((p) => p.scene === sceneId))

  return (
    <div className="flex h-full min-h-0">
      <nav aria-label={t('scene.ws.tree')} data-tour="scene-tree" className="flex w-72 shrink-0 flex-col gap-3 overflow-y-auto border-r border-slate-200 bg-white px-2 py-3">
        <button
          type="button"
          aria-pressed={picked.kind === 'details'}
          onClick={() => setPicked({ kind: 'details' })}
          className="rounded px-2 py-1 text-left text-sm font-bold text-slate-900 hover:bg-slate-50 aria-pressed:bg-teal-50"
        >
          {draft.title || t('common.untitled')}
          <span className="block text-xs font-normal text-slate-500">{t('scene.ws.details')}</span>
        </button>

        <TreeSection
          title={t('scene.ws.blocks')}
          action={t('scene.ws.addBlock')}
          actionTour="scene-add-block"
          onAction={() => setPalette('blocks')}
          extra={onMerge && <button type="button" data-tour="scene-merge" onClick={onMerge} className="rounded px-2 py-1 text-left text-sm text-teal-700 hover:bg-slate-100">{t('merge.open')}</button>}
        >
          {draft.blocks.length === 0 && <p className="px-2 text-sm text-slate-400">{t('scene.noBlocks')}</p>}
          {draft.blocks.map((b) => <BlockNode key={b.id} block={b} depth={0} selectedId={blockId} onSelect={pickBlock} />)}
        </TreeSection>

        <TreeSection title={t('scene.ws.setup')} tour="scene-setup">
          {sections.map((s) => (
            <div key={s} role="group" aria-label={t(`setup.section.${s}`)} className="flex flex-col gap-0.5">
              <h3 className="px-2 pt-1 text-xs font-semibold uppercase tracking-wide text-slate-500">{t(`setup.section.${s}`)}</h3>
              {draft.setupBlocks.filter((b) => b.section === s).map((b) => (
                <SetupNode key={b.id} block={b} depth={0} selectedId={picked.kind === 'setup' ? picked.id : null} onSelect={(id) => setPicked({ kind: 'setup', id })} />
              ))}
              <button
                type="button"
                aria-label={`${s === 'handout' ? t('setup.handout.add') : t('scene.ws.addSetup')}: ${t(`setup.section.${s}`)}`}
                onClick={() => setPalette({ section: s })}
                className="rounded py-1 pl-5 pr-2 text-left text-sm text-teal-700 hover:bg-slate-100"
              >
                {s === 'handout' ? t('setup.handout.add') : t('scene.ws.addSetup')}
              </button>
            </div>
          ))}
        </TreeSection>

        <section aria-label={t('scene.ws.attached')} className="flex flex-col gap-1">
          <h2 className="px-2 text-sm font-semibold text-slate-800">{t('scene.ws.attached')}</h2>
          {roles.length + items.length === 0 && <p className="px-2 text-sm text-slate-400">{t('scene.ws.attached.none')}</p>}
          {[...roles.map((r) => ({ key: `r${r.id}`, group: t('scene.ws.roles'), name: r.name || r.id })),
            ...items.map((i) => ({ key: `i${i.id}`, group: t('scene.ws.items'), name: i.name || i.id }))].map((x) => (
            <Link key={x.key} to={planPath(plan)} className="flex items-center gap-2 rounded px-2 py-1 text-sm text-slate-800 hover:bg-slate-100">
              <span className="truncate">{x.name}</span>
              <span className="ml-auto text-xs text-slate-400">{x.group}</span>
            </Link>
          ))}
          <p className="px-2 text-xs text-slate-400">{t('scene.ws.attached.hint')}</p>
        </section>
      </nav>

      {/* What is picked decides what the middle shows: a handout (or a block on one) is shown as the sheet it prints on; everything else as the phone. */}
      {pickedHandout
        ? (
            <section aria-label={t('scene.ws.handoutPreview')} data-tour="scene-preview" className="min-w-0 flex-1 overflow-auto bg-slate-100 p-6" onClick={(e) => { if (e.target === e.currentTarget) setPicked({ kind: 'setup', id: pickedHandout.id }) }}>
              <HandoutPreview handout={pickedHandout} blocks={draft.setupBlocks} selectedId={picked.kind === 'setup' ? picked.id : null} onSelect={(id) => setPicked({ kind: 'setup', id })} />
            </section>
          )
        : (
            <section aria-label={t('scene.ws.preview')} data-tour="scene-preview" className="min-w-0 flex-1 overflow-y-auto bg-slate-100 p-6" onClick={(e) => { if (e.target === e.currentTarget) setPicked({ kind: 'details' }) }}>
              <ScenePreview blocks={draft.blocks} selectedId={blockId} onSelect={pickBlock} refs={refs} className="mx-auto max-w-sm bg-white shadow-md" />
            </section>
          )}

      <aside data-tour="scene-panel" className="flex w-96 shrink-0 flex-col gap-3 overflow-y-auto border-l border-slate-200 bg-white p-3">
        {error && error.blockIndex === null && <ErrorBanner error={error} />}

        {picked.kind !== 'details' && (
          <div className="flex justify-end">
            <TourButton id={picked.kind === 'block' ? 'blockPanel' : 'setupPanel'} />
            <Tour id={picked.kind === 'block' ? 'blockPanel' : 'setupPanel'} />
          </div>
        )}

        {picked.kind === 'details' && (
          <Card className="flex flex-col gap-4">
            <TextInput label={t('scene.title')} value={draft.title} onChange={(e) => set({ title: e.target.value })} />
            <Select label={t('scene.medium')} value={draft.medium} onChange={(e) => set({ medium: e.target.value as SceneMedium })}>
              {(['Virtual', 'Physical', 'Hybrid'] as const).map((m) => <option key={m} value={m}>{t(`medium.${m}`)}</option>)}
            </Select>
            <TextInput label={t('scene.place')} value={draft.place ?? ''} onChange={(e) => set({ place: e.target.value === '' ? null : e.target.value })} />
            <TextArea label={t('scene.description')} rows={3} value={draft.description ?? ''} onChange={(e) => set({ description: e.target.value === '' ? null : e.target.value })} />
          </Card>
        )}
        {picked.kind === 'details' && detailsFooter}

        {picked.kind === 'block' && (
          <BlockPanels
            blocks={draft.blocks}
            onChange={(blocks) => set({ blocks })}
            selectedId={blockId}
            onSelect={pickBlock}
            allowedTypes={playerTypes}
            error={aboutSetup ? null : error}
            refs={refs}
            flags={flags}
            blockForm={(block, setConfig) => (
              block.type === 'chess-diagram' ? <ChessDiagramForm config={block.config} onChange={setConfig} />
                : block.type === 'cipher' ? <CipherForm config={block.config} onChange={setConfig} language={plan.language ?? 'da'} />
                  : null
            )}
            blockExtra={(block) => block.type === 'morse-lamp' && (
              <div className="flex flex-col gap-1">
                <Button onClick={addMorseChart} disabled={hasMorseChart}>{t('morse.addChart')}</Button>
                <p className="text-xs text-slate-500">{hasMorseChart ? t('morse.addChart.done') : t('morse.addChart.help')}</p>
              </div>
            )}
          />
        )}

        {picked.kind === 'setup' && (() => {
          const block = findSetup(draft.setupBlocks, picked.id)
          if (!block) return <p className="text-sm text-slate-500">{t('scene.ws.pick')}</p>
          // An error is reported against the top-level block that holds the broken one.
          const index = draft.setupBlocks.findIndex((b) => flattenSetup([b]).some((x) => x.id === block.id))
          const top = isTopLevel(draft.setupBlocks, block.id)
          const info = findBlockType(block.type)
          const replace = (next: SetupBlock) => set({ setupBlocks: updateSetup(draft.setupBlocks, block.id, () => next) })
          return (
            <Card className="flex flex-col gap-3">
              <div className="flex items-center justify-between">
                <span className="text-sm font-semibold text-slate-700">{info ? t(info.label) : block.type}</span>
                <div className="flex gap-1">
                <Button
                  variant="ghost"
                  aria-label={t('common.duplicate')}
                  onClick={() => {
                    const { blocks, copyId } = duplicateSetup(draft.setupBlocks, block.id)
                    set({ setupBlocks: blocks })
                    if (copyId) setPicked({ kind: 'setup', id: copyId })
                  }}
                >
                  <DocumentDuplicateIcon className="size-4" aria-hidden="true" />
                </Button>
                <Button
                  data-tour="panel-setup-delete"
                  variant="ghost"
                  aria-label={t('common.delete')}
                  onClick={() => { set({ setupBlocks: removeSetup(draft.setupBlocks, block.id) }); setPicked({ kind: 'details' }) }}
                >
                  <XMarkIcon className="size-4" aria-hidden="true" />
                </Button>
                </div>
              </div>
              {/* A block inside columns is in the section of the columns block. */}
              {top && (
                <Select data-tour="panel-setup-section" label={t('setup.section')} value={block.section} onChange={(e) => replace({ ...block, section: e.target.value as SetupSection })}>
                  {sections.filter((s) => s === 'handout' || !handoutOnlyTypes.includes(block.type)).map((s) => <option key={s} value={s}>{t(`setup.section.${s}`)}</option>)}
                </Select>
              )}
              {block.section === 'handout' && (
                <MoveToSelect
                  root={draft.setupBlocks as unknown as Block[]}
                  block={block as unknown as Block}
                  destinations={setupDestinations(draft.setupBlocks, block.id)}
                  describe={(d) => describeHandoutDestination(d, draft.setupBlocks, t)}
                  move={(root, id, to) => moveSetup(root as unknown as SetupBlock[], id, to) as unknown as Block[]}
                  onChange={(next) => set({ setupBlocks: next as unknown as SetupBlock[] })}
                />
              )}
              {areasOf(block.type).length > 0 && (
                <div className="flex flex-col gap-2">
                  <p className="text-xs text-slate-500">{t(block.type === 'handout' ? 'setup.handout.help' : block.type === 'box' ? 'setup.box.help' : 'setup.columns.help')}</p>
                  {areasOf(block.type).map((area) => (
                    <Button key={area} onClick={() => setPalette({ section: block.section, parent: { id: block.id, area } })}>
                      {t(area === 'left' ? 'setup.columns.add.left' : area === 'right' ? 'setup.columns.add.right' : 'setup.add.inside')}
                    </Button>
                  ))}
                </div>
              )}
              {(block.type === 'qr-pieces' || block.type === 'chess-diagram' || block.type === 'cipher' || block.type === 'coordinate-grid' || block.type === 'letter-grid' || (info && info.fields.length > 0)) && (
                <div data-tour="panel-setup-fields" className="flex flex-col gap-3">
                  {block.type === 'qr-pieces' && <QrPiecesForm config={block.config} onChange={(config) => replace({ ...block, config })} refs={refs} />}
                  {block.type === 'cipher' && <CipherForm config={block.config} onChange={(config) => replace({ ...block, config })} language={plan.language ?? 'da'} />}
                  {block.type === 'letter-grid' && <LetterGridForm config={block.config} onChange={(config) => replace({ ...block, config })} language={plan.language ?? 'da'} />}
                  {block.type === 'coordinate-grid' && <CoordinateGridForm config={block.config} onChange={(config) => replace({ ...block, config })} />}
                  {block.type === 'chess-diagram' && <ChessDiagramForm config={block.config} onChange={(config) => replace({ ...block, config })} />}
                  {info && info.fields.length > 0 && <ConfigForm fields={info.fields} config={block.config} onChange={(config) => replace({ ...block, config })} />}
                </div>
              )}
              {block.section === 'handout' && (() => {
                const text = handoutSolution(block, t)
                if (!text) return null
                // The solution goes to the run book as a text block, once: the button rests when that text is already there.
                const there = draft.setupBlocks.some((b) => b.section === 'runbook' && b.type === 'text' && b.config.text === text)
                return (
                  <div className="flex flex-col gap-1">
                    <Button
                      variant="secondary"
                      disabled={there}
                      onClick={() => {
                        const note = newBlock('text')
                        set({ setupBlocks: [...draft.setupBlocks, { id: note.id, section: 'runbook', type: 'text', config: { ...note.config, text } }] })
                      }}
                    >
                      {t('handout.solution.add')}
                    </Button>
                    {there && <p className="text-xs text-slate-500">{t('handout.solution.added')}</p>}
                  </div>
                )
              })()}
              {aboutSetup && error && error.blockIndexIn('$') === index && <ErrorBanner error={error} />}
            </Card>
          )
        })()}
      </aside>

      <Dialog open={palette !== null} onClose={() => setPalette(null)} title={t('scene.ws.palette')}>
        <div className="grid grid-cols-2 gap-2">
          {blockTypes.filter((b) => (typeof palette === 'object' && palette ? setupPaletteTypes(palette, draft.setupBlocks) : playerTypes).includes(b.type)).map((b) => (
            <Button key={b.type} onClick={() => (typeof palette === 'object' && palette ? addSetupBlock(b.type, palette.section, palette.parent) : addPlayerBlock(b.type))}>{t(b.label)}</Button>
          ))}
        </div>
      </Dialog>
    </div>
  )
}

/** Words for a place to move a handout block to: the page by its number, and the column or box on it. */
function describeHandoutDestination(d: Destination, blocks: SetupBlock[], t: ReturnType<typeof useT>): string {
  const container = d.parent as unknown as SetupBlock
  const page = handoutOf(blocks, container.id)
  const n = String(Math.max(1, blocks.filter((b) => b.section === 'handout' && b.type === 'handout').findIndex((b) => b.id === page?.id) + 1))
  if (container.type === 'handout') return t('handout.moveTo.page', { n })
  if (container.type === 'box') return t('handout.moveTo.box', { n })
  return t('handout.moveTo.columns', { n, area: t(d.area === 'left' ? 'block.area.left' : 'block.area.right') })
}

/**
 * What the palette offers for a step. The top of the handout section holds only handouts (a page each); inside a block, everything
 * the server allows there: a handout is never inside anything, and neither columns inside columns nor a box inside a box, however deep.
 */
function setupPaletteTypes(palette: { section: SetupSection; parent?: { id: string; area: string } }, blocks: SetupBlock[]): string[] {
  if (palette.section !== 'handout') return setupBlockTypes.filter((type) => !handoutOnlyTypes.includes(type))
  if (!palette.parent) return ['handout']
  const around = [...ancestorTypes(blocks, palette.parent.id), findSetup(blocks, palette.parent.id)?.type]
  return setupBlockTypes.filter((type) => type !== 'handout' && !(type === 'columns' && around.includes('columns')) && !(type === 'box' && around.includes('box')))
}

function TreeSection({ title, action, actionTour, onAction, extra, tour, children }: {
  title: string; action?: string; actionTour?: string; onAction?: () => void; extra?: ReactNode
  /** The tour anchor of the whole section. */
  tour?: string; children: ReactNode
}) {
  return (
    <section aria-label={title} data-tour={tour} className="flex flex-col gap-1">
      <h2 className="px-2 text-sm font-semibold text-slate-800">{title}</h2>
      {children}
      {action && <button type="button" data-tour={actionTour} onClick={onAction} className="rounded px-2 py-1 text-left text-sm text-teal-700 hover:bg-slate-100">{action}</button>}
      {extra}
    </section>
  )
}

/** A row of the setup tree for one step, and under it the steps inside a columns block, indented and named by column. */
function SetupNode({ block, depth, selectedId, onSelect }: { block: SetupBlock; depth: number; selectedId: string | null; onSelect: (id: string) => void }) {
  const t = useT()
  return (
    <>
      <button
        type="button"
        aria-pressed={block.id === selectedId}
        onClick={() => onSelect(block.id)}
        style={{ paddingLeft: `${1.25 + depth * 0.9}rem` }}
        className="rounded py-1 pr-2 text-left text-sm text-slate-800 hover:bg-slate-100 aria-pressed:bg-teal-50 aria-pressed:text-teal-900"
      >
        <span className="block truncate">{blockLabel(block, t)}</span>
      </button>
      {areasOf(block.type).flatMap((area) => (block.children?.[area] ?? []).map((child) => (
        <SetupNode key={child.id} block={child} depth={depth + 1} selectedId={selectedId} onSelect={onSelect} />
      )))}
    </>
  )
}

/** A row of the tree for one block, and under it the blocks inside it, indented. */
function BlockNode({ block, depth, selectedId, onSelect }: { block: Block; depth: number; selectedId: string | null; onSelect: (id: string) => void }) {
  const t = useT()
  const info = findBlockType(block.type)
  return (
    <>
      <button
        type="button"
        aria-pressed={block.id === selectedId}
        onClick={() => onSelect(block.id)}
        style={{ paddingLeft: `${0.5 + depth * 0.9}rem` }}
        className="flex items-center gap-2 rounded py-1 pr-2 text-left text-sm text-slate-800 hover:bg-slate-100 aria-pressed:bg-teal-50 aria-pressed:text-teal-900"
      >
        <span className="truncate">{blockLabel(block, t)}</span>
        {info?.interactive && <span className="shrink-0 rounded bg-teal-50 px-1 text-xs text-teal-800">{t('block.puzzle')}</span>}
        {block.visibleWhen != null && (
          <EyeIcon className="ml-auto h-4 w-4 shrink-0 text-orange-500" aria-hidden="true" aria-label={t('scene.ws.hidden')} />
        )}
      </button>
      {info?.areas && Object.values(block.children ?? {}).flat().map((child) => (
        <BlockNode key={child.id} block={child} depth={depth + 1} selectedId={selectedId} onSelect={onSelect} />
      ))}
    </>
  )
}


