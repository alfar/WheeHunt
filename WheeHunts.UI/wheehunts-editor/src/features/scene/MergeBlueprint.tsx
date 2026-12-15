import { ArrowLeftIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { BlueprintSummary, LeftOut, MergeResult, Plan } from '../../api/types'
import { Dialog } from '../../components/Dialog'
import { Button, ErrorBanner, Loading } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { BlueprintCatalogue } from '../plans/HuntFragments'

interface Props {
  plan: Plan
  sceneId: string
  open: boolean
  onClose: () => void
  /** Saves what the author has typed in the scene, so the merge lands after it. */
  beforeMerge: () => Promise<void>
  onMerged: (result: MergeResult) => void
}

/**
 * Brings one scene of a blueprint (own or published) into this scene: its content goes at the end of the lists.
 * First the blueprint is picked from the catalogue, then the scene of it to bring in.
 */
export function MergeDialog({ plan, sceneId, open, onClose, beforeMerge, onMerged }: Props) {
  const t = useT()
  return (
    <Dialog open={open} onClose={onClose} title={t('merge.title')} size="xl">
      <MergeSteps plan={plan} sceneId={sceneId} beforeMerge={beforeMerge} onMerged={onMerged} />
    </Dialog>
  )
}

function MergeSteps({ plan, sceneId, beforeMerge, onMerged }: Omit<Props, 'open' | 'onClose'>) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [blueprint, setBlueprint] = useState<BlueprintSummary | null>(null)
  const source = useLoad(async () => (blueprint ? api.getBlueprint(blueprint.id) : null), `merge-source-${blueprint?.id ?? ''}`)

  const merge = (sourceSceneId: string) => void action.run(async () => {
    await beforeMerge()
    onMerged(await api.mergeScene(plan, sceneId, { blueprintId: blueprint!.id, sceneId: sourceSceneId }))
  })

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-slate-600">{t('merge.help')}</p>
      {!blueprint && <BlueprintCatalogue actionLabel={t('merge.pick')} busy={false} exclude={plan.id} onPick={setBlueprint} />}
      {blueprint && (
        <section aria-label={t('merge.scene')} className="flex flex-col gap-2">
          <div className="flex items-center gap-3">
            <Button variant="ghost" onClick={() => setBlueprint(null)}><ArrowLeftIcon className="size-4" aria-hidden="true" />{t('merge.back')}</Button>
            <h3 className="text-sm font-semibold text-slate-700">{t('merge.scene')}: {blueprint.title || t('common.untitled')}</h3>
          </div>
          {source.state === 'loading' && <Loading />}
          {source.state === 'error' && <ErrorBanner error={source.error} onRetry={source.reload} />}
          {source.state === 'ready' && (
            <ul className="flex flex-col gap-2">
              {(source.data?.scenes ?? []).map((s) => (
                <li key={s.id} className="flex items-center justify-between gap-3 text-sm">
                  <span className="font-medium">{s.title || t('common.untitled')}</span>
                  <Button variant="primary" disabled={action.busy} onClick={() => merge(s.id)}>{t('merge.button')}</Button>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
      {action.error && <ErrorBanner error={action.error} />}
    </div>
  )
}

/** What the last merge did, and what it left out. Shown in the scene after the merge, because the scene form starts over. */
export function MergeNotice({ leftOut }: { leftOut: LeftOut[] }) {
  const t = useT()
  return (
    <div role="status" className="flex flex-col gap-1 rounded-md bg-teal-50 p-3 text-sm text-slate-700">
      <p>{t('merge.done')}</p>
      {leftOut.length > 0 && (
        <>
          <p>{t('merge.leftOut')}</p>
          <ul className="list-disc pl-5">
            {leftOut.map((l) => (
              <li key={`${l.kind}:${l.id}`}>{t(l.kind === 'condition' ? 'merge.leftOut.condition' : 'merge.leftOut.rule', { id: l.id })}</li>
            ))}
          </ul>
        </>
      )}
    </div>
  )
}
