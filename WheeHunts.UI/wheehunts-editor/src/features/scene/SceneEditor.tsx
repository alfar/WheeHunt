import type { ApiError } from '../../api/ApiError'
import type { Block, Scene, SceneInput, SceneMedium } from '../../api/types'
import { Card, ErrorBanner, SectionTitle, Select, TextArea, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { BlockListEditor } from './BlockListEditor'

/** Everything about a scene that the editor changes. Saved with two calls (fields, then blocks). */
export interface SceneDraft extends SceneInput {
  blocks: Block[]
}

export const toDraft = (scene: Scene): SceneDraft => ({
  title: scene.title,
  description: scene.description,
  medium: scene.medium,
  place: scene.place,
  blocks: scene.blocks,
})

interface Props {
  draft: SceneDraft
  onChange: (draft: SceneDraft) => void
  error?: ApiError | null
}

/** The pure form for one scene: no loading and no saving, so it is easy to try in Storybook. */
export function SceneEditor({ draft, onChange, error }: Props) {
  const t = useT()
  const set = (patch: Partial<SceneDraft>) => onChange({ ...draft, ...patch })
  const orNull = (value: string) => (value === '' ? null : value)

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
        <SectionTitle>{t('scene.blocks')}</SectionTitle>
        <BlockListEditor blocks={draft.blocks} onChange={(blocks) => set({ blocks })} error={error} />
      </div>

      {/* An error that is not about one block (for example a bad title) shows here. */}
      {error && error.blockIndex === null && <ErrorBanner error={error} />}
    </div>
  )
}
