import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Block, Scene, SceneInput, SceneMedium, SetupBlock, SetupSection } from '../../api/types'
import { Button, Card, ErrorBanner, SectionTitle, Select, TextArea, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { handoutOnlyTypes, newBlock, playerBlockTypes, setupBlockTypes } from '../blocks/blockTypes'
import type { PlanRefs } from '../rules/refs'
import { BlockListEditor } from './BlockListEditor'
import { SceneBlocksView } from './SceneBlocksView'

/** Everything about a scene that the editor changes. Saved with three calls (fields, blocks, setup blocks). */
export interface SceneDraft extends SceneInput {
  blocks: Block[]
  setupBlocks: SetupBlock[]
}

export const toDraft = (scene: Scene): SceneDraft => ({
  title: scene.title,
  description: scene.description,
  medium: scene.medium,
  place: scene.place,
  blocks: scene.blocks,
  setupBlocks: scene.setupBlocks,
})

const sections: SetupSection[] = ['setup', 'runbook', 'reset', 'handout']

const newSetupBlock = (type: string): SetupBlock => {
  const { id, config } = newBlock(type)
  return { id, section: handoutOnlyTypes.includes(type) ? 'handout' : 'setup', type, config }
}

const playerTypes = playerBlockTypes

interface Props {
  draft: SceneDraft
  onChange: (draft: SceneDraft) => void
  error?: ApiError | null
  /** What a block's "Show only when" can point at. Without it blocks show no such section. */
  refs?: PlanRefs
  flags?: string[]
  /** How the blocks start out: drawn as the phone draws them (default), or as a plain list of forms. */
  initialView?: 'preview' | 'list'
  /** A block to have open when the editor appears (the to-do list links to the block that is empty). */
  focusBlockId?: string | null
}

/** The pure form for one scene: no loading and no saving, so it is easy to try in Storybook. */
export function SceneEditor({ draft, onChange, error, refs, flags, initialView = 'preview', focusBlockId }: Props) {
  const t = useT()
  // The scene's blocks are drawn as the phone draws them, to click; the list is the plain form, kept for when that is easier.
  const [view, setView] = useState<'preview' | 'list'>(initialView)
  const set = (patch: Partial<SceneDraft>) => onChange({ ...draft, ...patch })
  const orNull = (value: string) => (value === '' ? null : value)
  const aboutSetup = error?.source === 'setup'

  return (
    <div className="flex flex-col gap-6">
      <Card className="flex flex-col gap-4">
        <TextInput label={t('scene.title')} value={draft.title} onChange={(e) => set({ title: e.target.value })} />
        <Select label={t('scene.medium')} value={draft.medium} onChange={(e) => set({ medium: e.target.value as SceneMedium })}>
          {(['Virtual', 'Physical', 'Hybrid'] as const).map((m) => <option key={m} value={m}>{t(`medium.${m}`)}</option>)}
        </Select>
        <TextInput label={t('scene.place')} value={draft.place ?? ''} onChange={(e) => set({ place: orNull(e.target.value) })} />
        <TextArea label={t('scene.description')} rows={2} value={draft.description ?? ''} onChange={(e) => set({ description: orNull(e.target.value) })} />
      </Card>

      <div>
        <SectionTitle
          action={(
            <div role="group" aria-label={t('scene.blocks')} className="flex gap-1">
              {(['preview', 'list'] as const).map((mode) => (
                <Button key={mode} variant={view === mode ? 'primary' : 'secondary'} aria-pressed={view === mode} onClick={() => setView(mode)}>
                  {t(`scene.blocks.view.${mode}`)}
                </Button>
              ))}
            </div>
          )}
        >
          {t('scene.blocks')}
        </SectionTitle>
        {view === 'preview' ? (
          <SceneBlocksView
            blocks={draft.blocks}
            onChange={(blocks) => set({ blocks })}
            allowedTypes={playerTypes}
            error={aboutSetup ? null : error}
            refs={refs}
            flags={flags}
            focusBlockId={focusBlockId}
          />
        ) : (
          <BlockListEditor
            items={draft.blocks}
            onChange={(blocks) => set({ blocks })}
            allowedTypes={playerTypes}
            create={newBlock}
            error={aboutSetup ? null : error}
            tree={{ root: draft.blocks, onChange: (blocks) => set({ blocks }) }}
            refs={refs}
            flags={flags}
          />
        )}
      </div>

      <div>
        <SectionTitle help={t('scene.setupBlocks.help')}>{t('scene.setupBlocks')}</SectionTitle>
        <BlockListEditor
          items={draft.setupBlocks}
          onChange={(setupBlocks) => set({ setupBlocks })}
          allowedTypes={setupBlockTypes}
          create={newSetupBlock}
          emptyText={t('scene.noSetupBlocks')}
          error={aboutSetup ? error : null}
          extra={(item, replace) => (
            <Select label={t('setup.section')} value={item.section} onChange={(e) => replace({ ...item, section: e.target.value as SetupSection })}>
              {sections.map((s) => <option key={s} value={s}>{t(`setup.section.${s}`)}</option>)}
            </Select>
          )}
        />
      </div>

      {/* An error that is not about one block (for example a bad title) shows here. */}
      {error && error.blockIndex === null && <ErrorBanner error={error} />}
    </div>
  )
}
