import { useState, type ReactNode } from 'react'
import { useApi } from '../../api/ApiContext'
import type { BlueprintSummary, Material, Plan } from '../../api/types'
import { Dialog } from '../../components/Dialog'
import { Button, ErrorBanner, Loading, Select, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n, useT } from '../../i18n/I18n'
import { navigate } from '../../router'
import { detailsFacts } from './blueprintFacts'
import { isFiltering, matchesFilter, noFilter, type BlueprintFilterState } from './blueprintFilter'

type Kind = 'hunt' | 'blueprint'

/**
 * Creating a hunt or a blueprint: a title, and what to start from. First choice is always the empty one; after it come
 * the blueprints the author may copy (their own and published ones), with filters on what a blueprint says about itself.
 * Nothing links the new plan to the one it was copied from. Opens the new plan in the editor.
 */
export function NewPlanDialog({ kind, open, onClose }: { kind: Kind; open: boolean; onClose: () => void }) {
  const t = useT()
  return (
    <Dialog open={open} onClose={onClose} title={t(kind === 'hunt' ? 'new.hunt.title' : 'new.blueprint.title')} size="xl" ownLayout>
      <NewPlanForm kind={kind} />
    </Dialog>
  )
}

function NewPlanForm({ kind }: { kind: Kind }) {
  const api = useApi()
  const { t, locale } = useI18n()
  const creating = useAction()
  const list = useLoad(() => api.listBlueprints(), 'new-plan-blueprints')
  const materials = useLoad(() => api.listMaterials(), 'new-plan-materials')

  const [title, setTitle] = useState('')
  // The title follows the choice until the author types one of their own.
  const [titleTyped, setTitleTyped] = useState(false)
  const [source, setSource] = useState<BlueprintSummary | null>(null)
  const [filter, setFilter] = useState<BlueprintFilterState>(() => noFilter(locale))

  const choose = (blueprint: BlueprintSummary | null) => {
    setSource(blueprint)
    if (!titleTyped) setTitle(blueprint?.title ?? '')
  }

  const submit = async () => {
    const input = { title: title.trim(), description: null, language: source?.language ?? locale, ...(source ? { blueprintId: source.id } : {}) }
    const created = await creating.run<Plan>(() => (kind === 'hunt' ? api.createHunt(input) : api.createBlueprint(input)))
    if (created) navigate(`/${kind === 'hunt' ? 'hunts' : 'blueprints'}/${created.id}`)
  }

  const all = list.state === 'ready' ? list.data : []
  const shown = all.filter((b) => matchesFilter(b, filter))
  // A choice that the filters hide is dropped, so what is created is always something the author can see.
  const visibleSource = source && shown.some((b) => b.id === source.id) ? source : null

  return (
    <form className="flex min-h-0 flex-1 flex-col" onSubmit={(e) => { e.preventDefault(); void submit() }}>
     <div className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-6 pb-4">
      <TextInput
        label={t('plans.titleLabel')}
        value={title}
        autoFocus
        onChange={(e) => { setTitle(e.target.value); setTitleTyped(true) }}
      />

      <fieldset className="flex flex-col gap-3">
        <legend className="mb-1 text-sm font-medium text-slate-700">{t('new.source')}</legend>
        <Filters filter={filter} onChange={setFilter} materials={materials.state === 'ready' ? materials.data : []} total={all.length} shown={shown.length} />
        <div role="radiogroup" aria-label={t('new.source')} className="grid gap-2 sm:grid-cols-2">
          <Option checked={visibleSource === null} onChoose={() => choose(null)} title={t(kind === 'hunt' ? 'new.empty.hunt' : 'new.empty.blueprint')}>
            {t('new.empty.body')}
          </Option>
          {list.state === 'ready' && shown.map((b) => (
            <BlueprintOption key={b.id} blueprint={b} checked={visibleSource?.id === b.id} onChoose={() => choose(b)} materials={materials.state === 'ready' ? materials.data : []} />
          ))}
        </div>
        {list.state === 'loading' && <Loading />}
        {list.state === 'error' && <ErrorBanner error={list.error} onRetry={list.reload} />}
        {list.state === 'ready' && shown.length === 0 && (
          <p className="text-sm text-slate-600">
            {t('new.none')}{' '}
            <button type="button" className="text-teal-700 hover:underline" onClick={() => setFilter(noFilter(''))}>{t('new.filter.clear')}</button>
          </p>
        )}
      </fieldset>

      {creating.error && <ErrorBanner error={creating.error} />}
     </div>
      <div className="flex shrink-0 justify-end border-t border-slate-200 bg-white px-6 py-3">
        <Button type="submit" variant="primary" disabled={creating.busy || title.trim() === ''}>
          {t(kind === 'hunt' ? 'new.create.hunt' : 'new.create.blueprint')}
        </Button>
      </div>
    </form>
  )
}

/** One choice in the "start from" list: a radio button that looks like a card. */
function Option({ checked, onChoose, title, children }: { checked: boolean; onChoose: () => void; title: string; children: ReactNode }) {
  return (
    <label className="flex cursor-pointer flex-col gap-1 rounded-lg border border-slate-200 bg-white p-3 text-sm hover:border-teal-600 has-checked:border-teal-600 has-checked:bg-teal-50 has-checked:ring-1 has-checked:ring-teal-600 has-focus-visible:outline-2 has-focus-visible:outline-teal-600">
      <input type="radio" name="source" className="sr-only" checked={checked} onChange={onChoose} />
      <span className="font-semibold text-slate-900">{title}</span>
      {children}
    </label>
  )
}

function BlueprintOption({ blueprint: b, checked, onChoose, materials }: {
  blueprint: BlueprintSummary
  checked: boolean
  onChoose: () => void
  materials: Material[]
}) {
  const t = useT()
  const facts = b.details ? detailsFacts(t, b.details, new Map(materials.map((m) => [m.id, m.name]))) : ''
  return (
    <Option checked={checked} onChoose={onChoose} title={b.title || t('common.untitled')}>
      {b.description && <span className="line-clamp-2 text-slate-600">{b.description}</span>}
      {facts && <span className="text-xs text-slate-500">{facts}</span>}
      <span className="text-xs text-slate-500">
        {t('common.sceneCount', { count: b.sceneCount })}
        {b.mine !== false
          ? <span className="ml-2 rounded bg-slate-100 px-1.5 py-0.5 text-slate-700">{t('new.mine')}</span>
          : null}
        {b.isPublic && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-teal-800">{t('home.public')}</span>}
      </span>
    </Option>
  )
}

function Filters({ filter, onChange, materials, total, shown }: {
  filter: BlueprintFilterState
  onChange: (filter: BlueprintFilterState) => void
  materials: Material[]
  total: number
  shown: number
}) {
  const t = useT()
  const set = <K extends keyof BlueprintFilterState>(key: K, value: BlueprintFilterState[K]) => onChange({ ...filter, [key]: value })
  const number = (text: string) => (text === '' ? null : Math.max(0, Number(text)))
  const toggleHave = (id: string) => set('have', filter.have.includes(id) ? filter.have.filter((x) => x !== id) : [...filter.have, id])

  return (
    <section aria-label={t('new.filters')} className="flex flex-col gap-3 rounded-lg bg-slate-50 p-3">
      <div className="grid gap-3 sm:grid-cols-3">
        <TextInput label={t('new.filter.search')} type="search" value={filter.text} onChange={(e) => set('text', e.target.value)} />
        <Select label={t('new.filter.scope')} value={filter.scope} onChange={(e) => set('scope', e.target.value as BlueprintFilterState['scope'])}>
          <option value="all">{t('new.scope.all')}</option>
          <option value="mine">{t('new.scope.mine')}</option>
          <option value="others">{t('new.scope.others')}</option>
        </Select>
        <Select label={t('fragments.add.language')} value={filter.language} onChange={(e) => set('language', e.target.value)}>
          <option value="">{t('fragments.add.language.all')}</option>
          <option value="da">Dansk</option>
          <option value="en">English</option>
        </Select>
        <TextInput label={t('new.filter.age')} type="number" min={0} max={120} value={filter.age ?? ''} onChange={(e) => set('age', number(e.target.value))} />
        <TextInput label={t('new.filter.prep')} type="number" min={0} value={filter.maxPrep ?? ''} onChange={(e) => set('maxPrep', number(e.target.value))} />
        <label className="flex items-end gap-2 pb-2 text-sm text-slate-700">
          <input type="checkbox" checked={filter.reusable} onChange={(e) => set('reusable', e.target.checked)} />
          {t('details.reusable')}
        </label>
      </div>

      {materials.length > 0 && (
        <details className="text-sm">
          <summary className="cursor-pointer font-medium text-slate-700">
            {t('new.filter.have')}{filter.have.length > 0 ? ` (${filter.have.length})` : ''}
          </summary>
          <p className="mt-1 text-xs text-slate-500">{t('new.filter.have.help')}</p>
          <div className="mt-2 grid max-h-40 gap-1 overflow-y-auto sm:grid-cols-3">
            {materials.map((m) => (
              <label key={m.id} className="flex items-center gap-2">
                <input type="checkbox" checked={filter.have.includes(m.id)} onChange={() => toggleHave(m.id)} />
                {m.name}
              </label>
            ))}
          </div>
        </details>
      )}

      <div className="flex items-center justify-between text-xs text-slate-500">
        <span role="status">{t('new.results', { shown, total })}</span>
        {isFiltering(filter) && (
          <button type="button" className="text-teal-700 hover:underline" onClick={() => onChange(noFilter(''))}>{t('new.filter.clear')}</button>
        )}
      </div>
    </section>
  )
}
