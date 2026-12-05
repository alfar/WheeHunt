import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Blueprint, BlueprintInput, RuleSet, ValidationIssue } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, Loading, SaveBar, SectionTitle, TextArea, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave, type Autosave } from '../../hooks/useAutosave'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { FlowSection } from '../flow/FlowSection'
import type { Selection } from '../flow/SceneGraph'
import { ValidationList } from '../flow/ValidationList'
import { flagNames } from '../rules/conditions'
import { planRefs, type PlanRefs } from '../rules/refs'
import { RulesEditor } from '../rules/RulesEditor'
import { useDefinitions } from './useDefinitions'

export function PlanPage({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const t = useT()
  const loaded = useLoad(() => api.getBlueprint(blueprintId), blueprintId)
  const hunts = useLoad(() => api.listHunts(), blueprintId)

  if (loaded.state === 'loading') return <Loading />
  if (loaded.state === 'error') return <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />

  return (
    <PlanBody
      key={loaded.data.id}
      plan={loaded.data}
      onChanged={loaded.reload}
      hunts={hunts.state === 'ready' ? hunts.data.filter((h) => h.blueprintId === loaded.data.id) : []}
      huntsError={hunts.state === 'error' ? hunts.error : null}
    />
  )
}

interface BodyProps {
  plan: Blueprint
  onChanged: () => void
  hunts: { id: string; name: string; entryPointCount: number }[]
  huntsError: ApiError | null
}

function PlanBody({ plan, onChanged, hunts, huntsError }: BodyProps) {
  // Roles and items are edited in the panel next to the graph and save themselves; the graph, the outline and the
  // panels all read this one copy, so a change shows everywhere at once.
  const definitions = useDefinitions(plan)
  const [selection, setSelection] = useState<Selection | null>(null)
  // The rules save themselves, and the locks on the connections suggest the flags the rules use, so the plan holds them.
  const api = useApi()
  const rules = useAutosave<RuleSet>(plan.rules ?? {}, async (next) => {
    await api.setRules(plan.id, next)
    onChanged()
  })
  const flags = flagNames(rules.value, plan.connections.map((c) => c.unlockWhen))

  return (
    <div className="flex flex-col gap-8">
      <PlanDetails plan={plan} />
      <FlowSection plan={plan} definitions={definitions} onChanged={onChanged} selected={selection} onSelect={setSelection} flags={flags} />
      <RulesSection
        rules={rules}
        flags={flags}
        refs={planRefs({ scenes: plan.scenes, items: definitions.items, characters: definitions.characters })}
      />
      <ChecksSection plan={plan} onShow={(issue) => setSelection(selectionFor(issue))} />

      <div>
        <HuntsSection blueprintId={plan.id} hunts={hunts} error={huntsError} />
      </div>

      <DeletePlan blueprintId={plan.id} />
    </div>
  )
}

function PlanDetails({ plan }: { plan: Blueprint }) {
  const api = useApi()
  const t = useT()
  const initial: BlueprintInput = { title: plan.title, description: plan.description, language: plan.language }
  const { value, update, status, error, saveNow } = useAutosave<BlueprintInput>(initial, async (input) => {
    await api.updateBlueprint(plan.id, input)
  })

  return (
    <div className="flex flex-col gap-4">
      <Link to="/" className="text-sm text-teal-700 hover:underline">← {t('nav.plans')}</Link>
      <div className="sticky top-0 z-10 -mx-4 flex items-center justify-between gap-4 border-b border-slate-200 bg-slate-50/95 px-4 py-3 backdrop-blur">
        <h1 className="truncate text-2xl font-bold text-slate-900">{value.title || t('common.untitled')}</h1>
        <SaveBar status={status} onSave={() => void saveNow()} />
      </div>
      <Card className="flex flex-col gap-4">
        <TextInput label={t('plans.titleLabel')} value={value.title} onChange={(e) => update({ ...value, title: e.target.value })} />
        <TextArea
          label={t('plans.descriptionLabel')}
          rows={2}
          value={value.description ?? ''}
          onChange={(e) => update({ ...value, description: e.target.value || null })}
        />
        {error && <ErrorBanner error={error} />}
      </Card>
    </div>
  )
}

/** What an issue points at on the graph: the scene itself, or the connection a lock is on (found by its scenes). */
function selectionFor(issue: ValidationIssue): Selection | null {
  if (issue.code === 'scene.unreachable' && issue.subject) return { kind: 'scene', id: issue.subject }
  if (issue.code === 'connection.lock.unsatisfiable' && issue.subject) return { kind: 'connection', id: issue.subject }
  return null
}

/** What happens in the game: rules, written with pickers for the plan's own scenes, puzzles and items. They save themselves. */
function RulesSection({ rules, refs, flags }: { rules: Autosave<RuleSet>; refs: PlanRefs; flags: string[] }) {
  const t = useT()
  return (
    <div>
      <SectionTitle help={t('rules.help')} action={<SaveBar status={rules.status} onSave={() => void rules.saveNow()} />}>{t('rules.title')}</SectionTitle>
      <RulesEditor rules={rules.value} onChange={rules.update} refs={refs} flags={flags} error={rules.error} />
    </div>
  )
}

/** What the validator finds in the plan. It looks again whenever the plan was saved, and on request. */
function ChecksSection({ plan, onShow }: { plan: Blueprint; onShow: (issue: ValidationIssue) => void }) {
  const api = useApi()
  const t = useT()
  const checks = useLoad(() => api.validateBlueprint(plan.id), `${plan.id}:${plan.updatedAt}`)
  return (
    <div>
      <SectionTitle help={t('check.help')} action={<Button onClick={checks.reload}>{t('check.again')}</Button>}>{t('check.title')}</SectionTitle>
      {checks.state === 'loading' && <Loading />}
      {checks.state === 'error' && <ErrorBanner error={checks.error} title={t('common.loadFailed')} onRetry={checks.reload} />}
      {checks.state === 'ready' && (
        <ValidationList
          issues={checks.data}
          sceneTitle={(id) => plan.scenes.find((s) => s.id === id)?.title || t('common.untitled')}
          onShow={onShow}
        />
      )}
    </div>
  )
}

function HuntsSection({ blueprintId, hunts, error }: { blueprintId: string; hunts: { id: string; name: string; entryPointCount: number }[]; error: ApiError | null }) {
  const api = useApi()
  const t = useT()
  const make = useAction()

  return (
    <div>
      <SectionTitle action={
        <Button variant="primary" disabled={make.busy} onClick={() => void make.run(async () => {
          const hunt = await api.createHunt(blueprintId, null)
          navigate(`/hunts/${hunt.id}`)
        })}>{t('plan.makeHunt')}</Button>
      }>{t('plan.hunts')}</SectionTitle>
      {(make.error ?? error) && <div className="mb-3"><ErrorBanner error={(make.error ?? error)!} /></div>}
      {hunts.length === 0 && <p className="text-sm text-slate-500">{t('plan.noHunts')}</p>}
      <ul className="flex flex-col gap-2">
        {hunts.map((hunt) => (
          <li key={hunt.id}>
            <Link to={`/hunts/${hunt.id}`} className="block rounded-lg border border-slate-200 bg-white p-3 hover:border-teal-600">
              {hunt.name} <span className="text-xs text-slate-500">· {t('common.sceneCount', { count: hunt.entryPointCount })}</span>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  )
}

function DeletePlan({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  return (
    <div className="border-t border-slate-200 pt-4">
      {action.error && <div className="mb-3"><ErrorBanner error={action.error} /></div>}
      <ConfirmButton
        disabled={action.busy}
        onConfirm={() => void action.run(async () => {
          await api.deleteBlueprint(blueprintId)
          navigate('/')
        })}
      >
        {t('plan.delete')}
      </ConfirmButton>
    </div>
  )
}
