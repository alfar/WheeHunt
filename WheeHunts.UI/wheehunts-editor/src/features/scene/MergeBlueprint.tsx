import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { LeftOut, MergeResult, Plan } from '../../api/types'
import { Button, Card, ErrorBanner, SectionTitle, Select } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n } from '../../i18n/I18n'
import { LanguageFilter } from '../plans/HuntFragments'

interface Props {
  plan: Plan
  sceneId: string
  /** Saves what the author has typed in the scene, so the merge lands after it. */
  beforeMerge: () => Promise<void>
  onMerged: (result: MergeResult) => void
  /** What the last merge left out, or null if none has been done. The page keeps it, because the scene form starts over after a merge. */
  leftOut: LeftOut[] | null
}

/** Brings one scene of a blueprint (own or published) into this scene: its content goes at the end of the lists. */
export function MergeBlueprint({ plan, sceneId, beforeMerge, onMerged, leftOut }: Props) {
  const api = useApi()
  const { t, locale } = useI18n()
  const action = useAction()
  const [language, setLanguage] = useState<string>(locale)
  const [blueprintId, setBlueprintId] = useState('')
  const [sourceSceneId, setSourceSceneId] = useState('')

  const list = useLoad(
    async () => (await api.listBlueprints({ language: language || undefined })).filter((b) => b.id !== plan.id),
    `merge-list-${language}`,
  )
  const source = useLoad(async () => (blueprintId ? api.getBlueprint(blueprintId) : null), `merge-source-${blueprintId}`)
  const blueprints = list.state === 'ready' ? list.data : []
  const scenes = source.state === 'ready' && source.data ? source.data.scenes : []

  const merge = () => void action.run(async () => {
    await beforeMerge()
    const result = await api.mergeScene(plan, sceneId, { blueprintId, sceneId: sourceSceneId })
    onMerged(result)
  })

  return (
    <section aria-label={t('merge.title')}>
      <SectionTitle help={t('merge.help')}>{t('merge.title')}</SectionTitle>
      <Card className="flex flex-col gap-3">
        <LanguageFilter value={language} onChange={(l) => { setLanguage(l); setBlueprintId(''); setSourceSceneId('') }} />
        {list.state === 'ready' && blueprints.length === 0
          ? <p className="text-sm text-slate-600">{t('merge.none')}</p>
          : (
            <Select label={t('merge.blueprint')} value={blueprintId} onChange={(e) => { setBlueprintId(e.target.value); setSourceSceneId('') }}>
              <option value="">{t('merge.choose')}</option>
              {blueprints.map((b) => <option key={b.id} value={b.id}>{b.title || t('common.untitled')}</option>)}
            </Select>
          )}
        {blueprintId && (
          <Select label={t('merge.scene')} value={sourceSceneId} onChange={(e) => setSourceSceneId(e.target.value)}>
            <option value="">{t('merge.choose')}</option>
            {scenes.map((s) => <option key={s.id} value={s.id}>{s.title || t('common.untitled')}</option>)}
          </Select>
        )}
        <div>
          <Button variant="primary" disabled={action.busy || !blueprintId || !sourceSceneId} onClick={merge}>{t('merge.button')}</Button>
        </div>
        {action.error && <ErrorBanner error={action.error} />}
        {leftOut && (
          <div role="status" className="flex flex-col gap-1 text-sm text-slate-700">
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
        )}
      </Card>
    </section>
  )
}
