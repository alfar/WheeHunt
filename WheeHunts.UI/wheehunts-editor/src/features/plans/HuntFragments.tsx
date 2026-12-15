import { useState, type ReactNode } from 'react'
import { useApi } from '../../api/ApiContext'
import type { AddedBlueprint, BlueprintSummary, Hunt, LeftOut, LiftResult } from '../../api/types'
import { Button, Card, ErrorBanner, Loading, SectionTitle, Select, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n, useT, type MessageKey } from '../../i18n/I18n'
import { Link } from '../../router'
import { detailsFacts } from './blueprintFacts'

interface Props {
  hunt: Hunt
  /** Called after the hunt changed on the server, so the page loads it again. */
  onChanged: () => void
}

// Reusing parts of hunts has two halves, each in its own dialog of the editor: `LiftSection` (Share) makes a
// blueprint of some scenes, and `AddBlueprintSection` (Blueprints) copies one in. A dialog only builds its content while
// it is open, so the list of blueprints is read afresh each time and needs no refresh after a lift.

const leftOutText: Record<string, MessageKey> = {
  'rule.outside': 'fragments.leftOut.rule.outside',
  'rule.unattached': 'fragments.leftOut.rule.unattached',
  'condition.outside': 'fragments.leftOut.condition.outside',
}

/** Pick scenes, name the blueprint, and see afterwards what the lift could not take along. */
export function LiftSection({ hunt, initialScene }: { hunt: Hunt; /** A scene to start with ticked, for example the one chosen on the map. */ initialScene?: string | null }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [picked, setPicked] = useState<string[]>(() => (initialScene && hunt.scenes.some((s) => s.id === initialScene) ? [initialScene] : []))
  const [title, setTitle] = useState('')
  const [result, setResult] = useState<LiftResult | null>(null)

  const toggle = (id: string) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...p, id]))
  const lift = async () => {
    const made = await action.run(() => api.liftScenes(hunt.id, { sceneIds: picked, title: title.trim(), description: null }))
    if (made) { setResult(made); setPicked([]); setTitle('') }
  }

  return (
    <div>
      <SectionTitle help={t('fragments.lift.help')}>{t('fragments.lift.title')}</SectionTitle>
      <Card className="flex flex-col gap-4">
        <fieldset data-tour="share-pick" className="flex flex-col gap-1">
          <legend className="mb-1 text-sm font-medium text-slate-700">{t('fragments.lift.pick')}</legend>
          {hunt.scenes.map((scene) => (
            <label key={scene.id} className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={picked.includes(scene.id)} onChange={() => toggle(scene.id)} />
              {scene.title || t('common.untitled')}
            </label>
          ))}
        </fieldset>
        <form data-tour="share-lift" className="flex items-end gap-3" onSubmit={(e) => { e.preventDefault(); void lift() }}>
          <div className="max-w-md flex-1">
            <TextInput label={t('plans.titleLabel')} value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <Button type="submit" variant="primary" disabled={action.busy || picked.length === 0 || title.trim() === ''}>{t('fragments.lift.button')}</Button>
        </form>
        {action.error && <ErrorBanner error={action.error} />}
        {result && <LiftReport result={result} />}
      </Card>
    </div>
  )
}

function LiftReport({ result }: { result: LiftResult }) {
  const t = useT()
  return (
    <div role="status" className="flex flex-col gap-2 rounded-md bg-teal-50 p-3 text-sm">
      <p className="font-medium">{t('fragments.lift.done', { title: result.blueprint.title })}</p>
      {result.leftOut.length > 0 && (
        <div>
          <p className="font-medium">{t('fragments.lift.leftOut')}</p>
          <ul className="list-disc pl-5">
            {result.leftOut.map((l) => <li key={`${l.kind}-${l.id}`}>{leftOutMessage(t, l)}</li>)}
          </ul>
        </div>
      )}
      <Link to={`/blueprints/${result.blueprint.id}`} className="text-teal-700 hover:underline">{t('fragments.lift.open')}</Link>
    </div>
  )
}

function leftOutMessage(t: ReturnType<typeof useT>, l: LeftOut) {
  const key = leftOutText[`${l.kind}.${l.reason}`]
  return key ? t(key, { id: l.id }) : `${l.kind} ${l.id}`
}

/** The author's blueprints, each with an Add button. After adding, says where the new scenes should be connected. */
export function AddBlueprintSection({ hunt, onChanged }: Props) {
  const api = useApi()
  const { t } = useI18n()
  const action = useAction()
  const [added, setAdded] = useState<{ blueprint: BlueprintSummary; result: AddedBlueprint } | null>(null)

  const add = async (blueprint: BlueprintSummary) => {
    const result = await action.run(() => api.addBlueprint(hunt.id, blueprint.id))
    if (result) { setAdded({ blueprint, result }); onChanged() }
  }

  return (
    <div>
      <SectionTitle help={t('fragments.add.help')}>{t('fragments.add.title')}</SectionTitle>
      <Card className="flex flex-col gap-3">
        <BlueprintCatalogue actionLabel={t('fragments.add.button')} busy={action.busy} onPick={add} />
        {action.error && <ErrorBanner error={action.error} />}
        {added && <ConnectHints hunt={hunt} added={added.result} title={added.blueprint.title} />}
      </Card>
    </div>
  )
}

/**
 * The catalogue of blueprints to take from: the author's own, then the ones other authors published (in the editor's
 * language first, or all). Each has a button that hands it to `onPick`. Used to add a blueprint to a hunt and to merge
 * one into a scene. `exclude` leaves out a blueprint, such as the one being edited.
 */
export function BlueprintCatalogue({ actionLabel, busy, onPick, exclude }: {
  actionLabel: string
  busy: boolean
  onPick: (blueprint: BlueprintSummary) => void
  exclude?: string
}) {
  const api = useApi()
  const { t, locale } = useI18n()
  const [language, setLanguage] = useState<string>(locale)
  const mine = useLoad(() => api.listBlueprints({ scope: 'mine' }), 'blueprints')
  const others = useLoad(
    async () => (await api.listBlueprints({ scope: 'public', language: language || undefined })).filter((b) => b.mine === false),
    `public-${language}`,
  )
  const mineList = mine.state === 'ready' ? mine.data.filter((b) => b.id !== exclude) : []
  const othersList = others.state === 'ready' ? others.data.filter((b) => b.id !== exclude) : []

  return (
    <>
      {mine.state === 'loading' && <Loading />}
      {mine.state === 'error' && <ErrorBanner error={mine.error} onRetry={mine.reload} />}
      {mine.state === 'ready' && (
        mineList.length === 0
          ? <p className="text-sm text-slate-600">{t('fragments.add.none')}</p>
          : <BlueprintGroup title={t('fragments.add.mine')} items={mineList} busy={busy} actionLabel={actionLabel} onAdd={onPick} />
      )}
      {others.state === 'error' && <ErrorBanner error={others.error} onRetry={others.reload} />}
      <BlueprintGroup
        title={t('fragments.add.others')}
        help={t('fragments.add.othersHelp')}
        items={othersList}
        busy={busy}
        actionLabel={actionLabel}
        onAdd={onPick}
      >
        <LanguageFilter value={language} onChange={setLanguage} />
      </BlueprintGroup>
    </>
  )
}

/** A list of blueprints with an Add button each; one that says what it suits and needs shows that too. Nothing is shown for an empty group. */
function BlueprintGroup({ title, help, items, busy, onAdd, actionLabel, children }: {
  title: string
  help?: string
  items: BlueprintSummary[]
  busy: boolean
  actionLabel: string
  onAdd: (blueprint: BlueprintSummary) => void
  /** Shown under the title, for example the language filter. */
  children?: ReactNode
}) {
  const t = useT()
  const api = useApi()
  // Only blueprints with details need the catalogue (to name their materials), so it is asked for only when there are some.
  const materials = useLoad(async () => (items.some((b) => b.details) ? api.listMaterials() : []), `materials-${items.length}`)
  const names = new Map(materials.state === 'ready' ? materials.data.map((m) => [m.id, m.name]) : [])

  return (
    <section aria-label={title} className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold text-slate-700">{title}</h3>
      {help && <p className="text-sm text-slate-600">{help}</p>}
      {children}
      <ul className="flex flex-col gap-2">
        {items.map((b) => {
          const facts = b.details ? detailsFacts(t, b.details, names) : ''
          return (
            <li key={b.id} className="flex items-start justify-between gap-3">
              <span className="text-sm">
                <span className="font-medium">{b.title || t('common.untitled')}</span>
                <span className="ml-2 text-slate-500">{t('common.sceneCount', { count: b.sceneCount })}</span>
                {b.description && <span className="block text-slate-600">{b.description}</span>}
                {facts && <span className="block text-slate-500">{facts}</span>}
              </span>
              <Button disabled={busy} onClick={() => onAdd(b)}>{actionLabel}</Button>
            </li>
          )
        })}
      </ul>
    </section>
  )
}

/**
 * The language to look in: the editor's own by default, or all of them. Used by the add list and by the merge panel, so
 * both look the same way.
 */
export function LanguageFilter({ value, onChange }: { value: string; onChange: (language: string) => void }) {
  const t = useT()
  return (
    <Select label={t('fragments.add.language')} value={value} onChange={(e) => onChange(e.target.value)}>
      <option value="">{t('fragments.add.language.all')}</option>
      <option value="da">Dansk</option>
      <option value="en">English</option>
    </Select>
  )
}

/** Where to hook the new scenes up: the blueprint's entry and exit scene, when it marked them. */
function ConnectHints({ hunt, added, title }: { hunt: Hunt; added: AddedBlueprint; title: string }) {
  const t = useT()
  const hint = (key: 'fragments.add.entry' | 'fragments.add.exit', sceneId: string | null) => {
    const scene = sceneId ? added.hunt.scenes.find((s) => s.id === sceneId) : null
    if (!scene) return null
    return (
      <li key={key}>
        {t(key, { scene: scene.title || t('common.untitled') })}{' '}
        <Link to={`/hunts/${hunt.id}/scenes/${scene.id}`} className="text-teal-700 hover:underline">{t('fragments.add.show')}</Link>
      </li>
    )
  }
  return (
    <div role="status" className="flex flex-col gap-1 rounded-md bg-teal-50 p-3 text-sm">
      <p className="font-medium">{t('fragments.add.done', { count: Object.keys(added.scenes).length, title: title || t('common.untitled') })}</p>
      <ul className="list-disc pl-5">
        {hint('fragments.add.entry', added.entrySceneId)}
        {hint('fragments.add.exit', added.exitSceneId)}
      </ul>
    </div>
  )
}
