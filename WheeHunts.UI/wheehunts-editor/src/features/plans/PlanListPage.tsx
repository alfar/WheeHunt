import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import { Button, Card, ErrorBanner, Loading, SectionTitle, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n } from '../../i18n/I18n'
import { Link, navigate } from '../../router'

export function PlanListPage() {
  const api = useApi()
  const { t, locale } = useI18n()
  const loaded = useLoad(() => api.listBlueprints(), 'plans')
  const create = useAction()
  const [title, setTitle] = useState('')

  const submit = async () => {
    const plan = await create.run(() => api.createBlueprint({ title, description: null, language: locale }))
    if (plan) navigate(`/plans/${plan.id}`)
  }

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-bold text-slate-900">{t('plans.title')}</h1>

      <Card>
        <form className="flex items-end gap-3" onSubmit={(e) => { e.preventDefault(); void submit() }}>
          <div className="flex-1">
            <TextInput label={t('plans.titleLabel')} value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <Button type="submit" variant="primary" disabled={create.busy || title.trim() === ''}>{t('plans.new')}</Button>
        </form>
        {create.error && <div className="mt-3"><ErrorBanner error={create.error} /></div>}
      </Card>

      {loaded.state === 'loading' && <Loading />}
      {loaded.state === 'error' && <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />}
      {loaded.state === 'ready' && (
        loaded.data.length === 0
          ? <p className="text-slate-600">{t('plans.empty')}</p>
          : (
            <ul className="grid gap-3 sm:grid-cols-2">
              {loaded.data.map((plan) => (
                <li key={plan.id}>
                  <Link to={`/plans/${plan.id}`} className="block rounded-lg border border-slate-200 bg-white p-4 shadow-sm hover:border-teal-600">
                    <SectionTitle>{plan.title || t('common.untitled')}</SectionTitle>
                    {plan.description && <p className="mb-2 line-clamp-2 text-sm text-slate-600">{plan.description}</p>}
                    <p className="text-xs text-slate-500">{t('common.sceneCount', { count: plan.sceneCount })}</p>
                  </Link>
                </li>
              ))}
            </ul>
          )
      )}
    </div>
  )
}
