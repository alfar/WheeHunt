import { ArrowLeftIcon } from '@heroicons/react/24/outline'
import { useRef, useState } from 'react'
import { useApi } from '../../api/ApiContext'
import { ApiError } from '../../api/ApiError'
import type { LeftOut, MergeResult, Plan, PlanKind, Scene } from '../../api/types'
import { ConfirmButton, ErrorBanner, Loading, SaveBar } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave } from '../../hooks/useAutosave'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { PlanKindProvider } from '../plans/PlanKindContext'
import { planPath, usePlan } from '../plans/usePlan'
import { Tour, TourButton } from '../tour/Tour'
import { flagNames } from '../rules/conditions'
import { planRefs } from '../rules/refs'
import { MergeDialog, MergeNotice } from './MergeBlueprint'
import { toDraft, type SceneDraft } from './SceneEditor'
import { SceneWorkspace } from './SceneWorkspace'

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
  // A merge changes the scene on the server; the plan it returns replaces what was loaded, and the form starts over from it.
  const [mergedState, setMerged] = useState<{ sceneId: string; plan: Plan; leftOut: LeftOut[]; count: number } | null>(null)
  // Only for the scene it happened in; another scene is loaded as usual.
  const merged = mergedState && mergedState.sceneId === sceneId && mergedState.plan.id === planId ? mergedState : null

  if (loaded.state === 'loading') return <Loading />
  if (loaded.state === 'error') return <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />

  const plan = merged ? merged.plan : loaded.data
  const scene = plan.scenes.find((s) => s.id === sceneId)
  if (!scene) return <p className="text-slate-600">404</p>

  return (
    <PlanKindProvider kind={kind}>
      <SceneForm
        key={`${scene.id}:${merged?.count ?? 0}`}
        scene={scene}
        plan={plan}
        focusBlockId={blockId ?? null}
        merged={merged?.leftOut ?? null}
        onMerged={(result) => { setMerged((m) => ({ sceneId, plan: result.plan, leftOut: result.leftOut, count: (m?.count ?? 0) + 1 })); loaded.reload() }}
      />
    </PlanKindProvider>
  )
}

function SceneForm({ scene, plan, focusBlockId, merged, onMerged }: {
  scene: Scene
  plan: Plan
  focusBlockId: string | null
  /** What the last merge left out (null: nothing merged yet). Kept by the page, because the form starts over after a merge. */
  merged: LeftOut[] | null
  onMerged: (result: MergeResult) => void
}) {
  const api = useApi()
  const t = useT()
  const remove = useAction()
  const [merging, setMerging] = useState(false)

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
    <div className="flex h-full min-h-0 flex-col">
      <div className="flex shrink-0 items-center justify-between gap-4 border-b border-slate-200 bg-white px-4 py-2">
        <div className="flex min-w-0 items-center gap-3">
          <Link to={planPath(plan)} className="inline-flex shrink-0 items-center gap-1 text-sm text-teal-700 hover:underline"><ArrowLeftIcon className="size-4" aria-hidden="true" />{plan.title}</Link>
          <h1 className="truncate text-lg font-bold text-slate-900">{value.title || t('common.untitled')}</h1>
        </div>
        <div className="flex shrink-0 items-center gap-3">
          <TourButton id="scene" />
          <SaveBar status={status} onSave={() => void saveNow()} />
        </div>
      </div>
      <Tour id="scene" />

      <MergeDialog plan={plan} sceneId={scene.id} open={merging} onClose={() => setMerging(false)} beforeMerge={saveNow} onMerged={onMerged} />

      <div className="min-h-0 flex-1">
        <SceneWorkspace
          plan={plan}
          sceneId={scene.id}
          draft={value}
          onChange={update}
          error={error}
          refs={refs}
          flags={flags}
          focusBlockId={focusBlockId}
          onMerge={() => setMerging(true)}
          detailsFooter={(
            <>
              {merged && <MergeNotice leftOut={merged} />}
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
            </>
          )}
        />
      </div>
    </div>
  )
}
