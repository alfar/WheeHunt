import { useState, type ReactNode } from 'react'
import { useApi } from '../../api/ApiContext'
import type { PlanInput } from '../../api/types'
import { Button, Card, ErrorBanner, Loading, SectionTitle, Select, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n, type MessageKey } from '../../i18n/I18n'
import { Link, navigate } from '../../router'

interface Entry {
  id: string
  title: string
  description?: string | null
  sceneCount: number
  /** Published: every author can read and add it. */
  isPublic?: boolean
}

/** The start page: the author's hunts first, then the blueprint library below. */
export function HomePage() {
  const api = useApi()
  const { locale, t } = useI18n()
  const input = (title: string): PlanInput => ({ title, description: null, language: locale })
  // A new hunt can start blank or as a copy of one of the blueprints.
  const blueprints = useLoad(() => api.listBlueprints({ scope: 'mine' }), 'home-blueprints')
  // Published by others: only the ones in the language of the editor are offered here (the add list has a filter).
  const published = useLoad(async () => (await api.listBlueprints({ scope: 'public', language: locale })).filter((b) => b.mine === false), `home-public-${locale}`)
  const [blueprintId, setBlueprintId] = useState('')
  const own = blueprints.state === 'ready' ? blueprints.data : []
  const recipes = published.state === 'ready' ? published.data : []
  const fromBlueprint = (own.length > 0 || recipes.length > 0) && (
    <Select label={t('home.fromBlueprint')} value={blueprintId} onChange={(e) => setBlueprintId(e.target.value)}>
      <option value="">{t('home.blank')}</option>
      {own.length > 0 && (
        <optgroup label={t('fragments.add.mine')}>
          {own.map((b) => <option key={b.id} value={b.id}>{b.title || t('common.untitled')}</option>)}
        </optgroup>
      )}
      {recipes.length > 0 && (
        <optgroup label={t('fragments.add.others')}>
          {recipes.map((b) => <option key={b.id} value={b.id}>{b.title}</option>)}
        </optgroup>
      )}
    </Select>
  )
  return (
    <div className="flex flex-col gap-10">
      <PlanList
        title="home.hunts"
        newLabel="home.newHunt"
        emptyText="home.noHunts"
        basePath="/hunts"
        extra={fromBlueprint || undefined}
        load={() => api.listHunts()}
        create={async (title) => (await api.createHunt({ ...input(title), ...(blueprintId ? { blueprintId } : {}) })).id}
      />
      <PlanList
        title="home.blueprints"
        help="home.blueprintsHelp"
        newLabel="home.newBlueprint"
        emptyText="home.noBlueprints"
        basePath="/blueprints"
        load={() => api.listBlueprints({ scope: 'mine' })}
        create={async (title) => (await api.createBlueprint(input(title))).id}
      />
    </div>
  )
}

interface ListProps {
  title: MessageKey
  help?: MessageKey
  newLabel: MessageKey
  emptyText: MessageKey
  basePath: string
  /** Shown next to the title field in the form for a new one. */
  extra?: ReactNode
  load: () => Promise<Entry[]>
  /** Makes a new one with this title and returns its id. */
  create: (title: string) => Promise<string>
}

function PlanList({ title, help, newLabel, emptyText, basePath, extra, load, create }: ListProps) {
  const { t } = useI18n()
  const loaded = useLoad(load, basePath)
  const creating = useAction()
  const [name, setName] = useState('')

  const submit = async () => {
    const id = await creating.run(() => create(name))
    if (id) navigate(`${basePath}/${id}`)
  }

  return (
    <section className="flex flex-col gap-4">
      <SectionTitle help={help ? t(help) : undefined}>{t(title)}</SectionTitle>

      <Card>
        <form className="flex items-end gap-3" onSubmit={(e) => { e.preventDefault(); void submit() }}>
          <div className="flex-1">
            <TextInput label={t('plans.titleLabel')} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          {extra}
          <Button type="submit" variant="primary" disabled={creating.busy || name.trim() === ''}>{t(newLabel)}</Button>
        </form>
        {creating.error && <div className="mt-3"><ErrorBanner error={creating.error} /></div>}
      </Card>

      {loaded.state === 'loading' && <Loading />}
      {loaded.state === 'error' && <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />}
      {loaded.state === 'ready' && (
        loaded.data.length === 0
          ? <p className="text-slate-600">{t(emptyText)}</p>
          : (
            <ul className="grid gap-3 sm:grid-cols-2">
              {loaded.data.map((entry) => (
                <li key={entry.id}>
                  <Link to={`${basePath}/${entry.id}`} className="block rounded-lg border border-slate-200 bg-white p-4 shadow-sm hover:border-teal-600">
                    <p className="mb-1 font-semibold text-slate-900">{entry.title || t('common.untitled')}</p>
                    {entry.description && <p className="mb-2 line-clamp-2 text-sm text-slate-600">{entry.description}</p>}
                    <p className="text-xs text-slate-500">
                      {t('common.sceneCount', { count: entry.sceneCount })}
                      {entry.isPublic && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-teal-800">{t('home.public')}</span>}
                    </p>
                  </Link>
                </li>
              ))}
            </ul>
          )
      )}
    </section>
  )
}
