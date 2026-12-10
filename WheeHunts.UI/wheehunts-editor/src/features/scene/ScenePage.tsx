import { useRef } from 'react'
import { useApi } from '../../api/ApiContext'
import { ApiError } from '../../api/ApiError'
import type { Plan, PlanKind, Scene } from '../../api/types'
import { ConfirmButton, ErrorBanner, Loading, SaveBar } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave } from '../../hooks/useAutosave'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { PlanKindProvider } from '../plans/PlanKindContext'
import { planPath, usePlan } from '../plans/usePlan'
import { flagNames } from '../rules/conditions'
import { planRefs } from '../rules/refs'
import { SceneEditor, toDraft, type SceneDraft } from './SceneEditor'

/** Both block lists report errors as `$[n]`, so say which list a failed save was about. */
async function tagged(source: NonNullable<ApiError['source']>, save: () => Promise<unknown>) {
  try {
    await save()
  } catch (e) {
    if (e instanceof ApiError) e.source = source
    throw e
  }
}

const fieldsOf =({ title, description, medium, place }: SceneDraft) => JSON.stringify({ title, description, medium, place })

interface PageProps {
  kind: PlanKind
  planId: string
  sceneId: string
  /** A block to open straight away (the to-do list of a hunt links to the block that is empty). */
  blockId?: string | null
}

export function ScenePage({ kind, planId, sceneId, blockId }: PageProps) {
  const t = useT()
  const loaded = usePlan(kind, planId, `${planId}/${sceneId}`)

  if (loaded.state === 'loading') return <Loading />
  if (loaded.state === 'error') return <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />

  const scene = loaded.data.scenes.find((s) => s.id === sceneId)
  if (!scene) return <p className="text-slate-600">404</p>

  return (
    <PlanKindProvider kind={kind}>
      <Link to={planPath(loaded.data)} className="text-sm text-teal-700 hover:underline">← {loaded.data.title}</Link>
      <SceneForm key={scene.id} scene={scene} plan={loaded.data} focusBlockId={blockId ?? null} />
    </PlanKindProvider>
  )
}

function SceneForm({ scene, plan, focusBlockId }: { scene: Scene; plan: Plan; focusBlockId: string | null }) {
  const api = useApi()
  const t = useT()
  const remove = useAction()

  // What the server has, so a save only sends the part that changed.
  const saved = useRef<SceneDraft>(toDraft(scene))

  const { value, update, status, error, saveNow } = useAutosave<SceneDraft>(toDraft(scene), async (draft) => {
    if (fieldsOf(draft) !== fieldsOf(saved.current)) {
      const { title, description, medium, place } = draft
      await api.updateScene(plan, scene.id, { title, description, medium, place })
      saved.current = { ...saved.current, title, description, medium, place }
    }
    if (JSON.stringify(draft.blocks) !== JSON.stringify(saved.current.blocks)) {
      await tagged('blocks', () => api.setBlocks(plan, scene.id, draft.blocks))
      saved.current = { ...saved.current, blocks: draft.blocks }
    }
    if (JSON.stringify(draft.setupBlocks) !== JSON.stringify(saved.current.setupBlocks)) {
      await tagged('setup', () => api.setSetupBlocks(plan, scene.id, draft.setupBlocks))
      saved.current = { ...saved.current, setupBlocks: draft.setupBlocks }
    }
  })

  // What a condition can point at. This scene's blocks come from the draft, so a puzzle added a moment ago is already listed.
  const refs = planRefs({ ...plan, scenes: plan.scenes.map((s) => (s.id === scene.id ? { ...s, title: value.title, blocks: value.blocks } : s)) })
  const flags = flagNames(plan.rules, plan.connections.map((c) => c.unlockWhen))

  return (
    <div className="mt-2 flex flex-col gap-4">
      <div className="sticky top-0 z-10 -mx-4 flex items-center justify-between gap-4 border-b border-slate-200 bg-slate-50/95 px-4 py-3 backdrop-blur">
        <h1 className="truncate text-2xl font-bold text-slate-900">{value.title || t('common.untitled')}</h1>
        <SaveBar status={status} onSave={() => void saveNow()} />
      </div>

      <SceneEditor draft={value} onChange={update} error={error} refs={refs} flags={flags} focusBlockId={focusBlockId} />

      <div className="border-t border-slate-200 pt-4">
        {remove.error && <ErrorBanner error={remove.error} />}
        <ConfirmButton
          disabled={remove.busy}
          onConfirm={() => void remove.run(async () => {
            await api.removeScene(plan, scene.id)
            navigate(planPath(plan))
          })}
        >
          {t('scene.delete')}
        </ConfirmButton>
      </div>
    </div>
  )
}
