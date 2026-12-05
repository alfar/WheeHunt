import { useRef } from 'react'
import { useApi } from '../../api/ApiContext'
import { ApiError } from '../../api/ApiError'
import type { Blueprint, Scene } from '../../api/types'
import { ConfirmButton, ErrorBanner, Loading, SaveBar } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave } from '../../hooks/useAutosave'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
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

export function ScenePage({ blueprintId, sceneId }: { blueprintId: string; sceneId: string }) {
  const api = useApi()
  const t = useT()
  const loaded = useLoad(() => api.getBlueprint(blueprintId), `${blueprintId}/${sceneId}`)

  if (loaded.state === 'loading') return <Loading />
  if (loaded.state === 'error') return <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />

  const scene = loaded.data.scenes.find((s) => s.id === sceneId)
  if (!scene) return <p className="text-slate-600">404</p>

  return (
    <>
      <Link to={`/plans/${blueprintId}`} className="text-sm text-teal-700 hover:underline">← {loaded.data.title}</Link>
      <SceneForm key={scene.id} blueprintId={blueprintId} scene={scene} plan={loaded.data} />
    </>
  )
}

function SceneForm({ blueprintId, scene, plan }: { blueprintId: string; scene: Scene; plan: Blueprint }) {
  const api = useApi()
  const t = useT()
  const remove = useAction()

  // What the server has, so a save only sends the part that changed.
  const saved = useRef<SceneDraft>(toDraft(scene))

  const { value, update, status, error, saveNow } = useAutosave<SceneDraft>(toDraft(scene), async (draft) => {
    if (fieldsOf(draft) !== fieldsOf(saved.current)) {
      const { title, description, medium, place } = draft
      await api.updateScene(blueprintId, scene.id, { title, description, medium, place })
      saved.current = { ...saved.current, title, description, medium, place }
    }
    if (JSON.stringify(draft.blocks) !== JSON.stringify(saved.current.blocks)) {
      await tagged('blocks', () => api.setBlocks(blueprintId, scene.id, draft.blocks))
      saved.current = { ...saved.current, blocks: draft.blocks }
    }
    if (JSON.stringify(draft.setupBlocks) !== JSON.stringify(saved.current.setupBlocks)) {
      await tagged('setup', () => api.setSetupBlocks(blueprintId, scene.id, draft.setupBlocks))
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

      <SceneEditor draft={value} onChange={update} error={error} refs={refs} flags={flags} />

      <div className="border-t border-slate-200 pt-4">
        {remove.error && <ErrorBanner error={remove.error} />}
        <ConfirmButton
          disabled={remove.busy}
          onConfirm={() => void remove.run(async () => {
            await api.removeScene(blueprintId, scene.id)
            navigate(`/plans/${blueprintId}`)
          })}
        >
          {t('scene.delete')}
        </ConfirmButton>
      </div>
    </div>
  )
}
