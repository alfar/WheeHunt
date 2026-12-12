import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { AddedBlueprint, BlueprintSummary, Hunt, LeftOut, LiftResult, RecipeInfo } from '../../api/types'
import { Button, Card, ErrorBanner, Loading, SectionTitle, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useI18n, useT, type MessageKey } from '../../i18n/I18n'
import { Link } from '../../router'

interface Props {
  hunt: Hunt
  /** Called after the hunt changed on the server, so the page loads it again. */
  onChanged: () => void
}

/** Reusing parts of hunts: lift scenes into a blueprint, and copy a blueprint in. */
export function HuntFragmentSections({ hunt, onChanged }: Props) {
  // A lift makes a blueprint, so the list of blueprints to add loads again.
  const [lifted, setLifted] = useState(0)
  return (
    <>
      <AddBlueprintSection hunt={hunt} onChanged={onChanged} version={lifted} />
      <LiftSection hunt={hunt} onLifted={() => setLifted((n) => n + 1)} />
    </>
  )
}

const leftOutText: Record<string, MessageKey> = {
  'rule.outside': 'fragments.leftOut.rule.outside',
  'rule.unattached': 'fragments.leftOut.rule.unattached',
  'condition.outside': 'fragments.leftOut.condition.outside',
}

/** Pick scenes, name the blueprint, and see afterwards what the lift could not take along. */
function LiftSection({ hunt, onLifted }: { hunt: Hunt; onLifted: () => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [picked, setPicked] = useState<string[]>([])
  const [title, setTitle] = useState('')
  const [result, setResult] = useState<LiftResult | null>(null)

  const toggle = (id: string) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...p, id]))
  const lift = async () => {
    const made = await action.run(() => api.liftScenes(hunt.id, { sceneIds: picked, title: title.trim(), description: null }))
    if (made) { setResult(made); setPicked([]); setTitle(''); onLifted() }
  }

  return (
    <div>
      <SectionTitle help={t('fragments.lift.help')}>{t('fragments.lift.title')}</SectionTitle>
      <Card className="flex flex-col gap-4">
        <fieldset className="flex flex-col gap-1">
          <legend className="mb-1 text-sm font-medium text-slate-700">{t('fragments.lift.pick')}</legend>
          {hunt.scenes.map((scene) => (
            <label key={scene.id} className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={picked.includes(scene.id)} onChange={() => toggle(scene.id)} />
              {scene.title || t('common.untitled')}
            </label>
          ))}
        </fieldset>
        <form className="flex items-end gap-3" onSubmit={(e) => { e.preventDefault(); void lift() }}>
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
function AddBlueprintSection({ hunt, onChanged, version }: Props & { version: number }) {
  const api = useApi()
  const { t, locale } = useI18n()
  const action = useAction()
  const blueprints = useLoad(() => api.listBlueprints(), `blueprints-${version}`)
  const [added, setAdded] = useState<{ blueprint: BlueprintSummary; result: AddedBlueprint } | null>(null)

  const add = async (blueprint: BlueprintSummary) => {
    const result = await action.run(() => api.addBlueprint(hunt.id, blueprint.id))
    if (result) { setAdded({ blueprint, result }); onChanged() }
  }

  return (
    <div>
      <SectionTitle help={t('fragments.add.help')}>{t('fragments.add.title')}</SectionTitle>
      <Card className="flex flex-col gap-3">
        {blueprints.state === 'loading' && <Loading />}
        {blueprints.state === 'error' && <ErrorBanner error={blueprints.error} onRetry={blueprints.reload} />}
        {blueprints.state === 'ready' && (
          blueprints.data.length === 0
            ? <p className="text-sm text-slate-600">{t('fragments.add.none')}</p>
            : (
              <>
                <BlueprintGroup title={t('fragments.add.mine')} items={blueprints.data.filter((b) => b.mine !== false)} busy={action.busy} onAdd={add} />
                <BlueprintGroup
                  title={t('fragments.add.recipes')}
                  help={t('fragments.add.recipesHelp')}
                  // Every recipe exists in each language; show the ones in the language of the editor.
                  items={blueprints.data.filter((b) => b.mine === false && (b.language ?? locale) === locale)}
                  busy={action.busy}
                  onAdd={add}
                />
              </>
            )
        )}
        {action.error && <ErrorBanner error={action.error} />}
        {added && <ConnectHints hunt={hunt} added={added.result} title={added.blueprint.title} />}
      </Card>
    </div>
  )
}

/** A list of blueprints with an Add button each; recipes show what they suit and need. Nothing is shown for an empty group. */
function BlueprintGroup({ title, help, items, busy, onAdd }: {
  title: string
  help?: string
  items: BlueprintSummary[]
  busy: boolean
  onAdd: (blueprint: BlueprintSummary) => void
}) {
  const t = useT()
  const api = useApi()
  // Only recipes need the catalogue (to name their materials), so it is asked for only when there are some.
  const materials = useLoad(async () => (items.some((b) => b.recipe) ? api.listMaterials() : []), `materials-${items.length}`)
  const names = new Map(materials.state === 'ready' ? materials.data.map((m) => [m.id, m.name]) : [])
  if (items.length === 0) return null

  return (
    <section aria-label={title} className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold text-slate-700">{title}</h3>
      {help && <p className="text-sm text-slate-600">{help}</p>}
      <ul className="flex flex-col gap-2">
        {items.map((b) => (
          <li key={b.id} className="flex items-start justify-between gap-3">
            <span className="text-sm">
              <span className="font-medium">{b.title || t('common.untitled')}</span>
              {b.recipe
                ? <span className="block text-slate-600">{b.description}</span>
                : <span className="ml-2 text-slate-500">{t('common.sceneCount', { count: b.sceneCount })}</span>}
              {b.recipe && <span className="block text-slate-500">{recipeFacts(t, b.recipe, names)}</span>}
            </span>
            <Button disabled={busy} onClick={() => onAdd(b)}>{t('fragments.add.button')}</Button>
          </li>
        ))}
      </ul>
    </section>
  )
}

/** One line about a recipe: ages, preparation time and what it needs (the optional ones marked). */
export function recipeFacts(t: ReturnType<typeof useT>, recipe: RecipeInfo, names: ReadonlyMap<string, string>): string {
  const name = (id: string) => names.get(id) ?? id
  const age = recipe.ageMin !== null && recipe.ageMax !== null
    ? t('recipe.age', { min: recipe.ageMin, max: recipe.ageMax })
    : recipe.ageMin !== null ? t('recipe.ageFrom', { min: recipe.ageMin }) : null
  const needs = [
    ...recipe.materials.map((m) => (m.optional ? t('recipe.optional', { name: name(m.id) }) : name(m.id))),
    ...recipe.tools.map(name),
  ]
  return [age, t('recipe.prep', { minutes: recipe.prepMinutes }), needs.length > 0 ? t('recipe.needs', { list: needs.join(', ') }) : null]
    .filter(Boolean).join(' · ')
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
