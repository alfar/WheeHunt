import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { Plan, PlanInput, PlanKind, RuleSet, ValidationIssue } from '../../api/types'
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
import { BlueprintSettings } from './BlueprintSettings'
import { HuntFragmentSections } from './HuntFragments'
import { HuntPlaySections } from './HuntSections'
import { PlanKindProvider } from './PlanKindContext'
import { useDefinitions } from './useDefinitions'
import { planPath, usePlan } from './usePlan'

/**
 * The page where a hunt or a blueprint is edited. They are the same page: scenes, roles, items, rules and checks. A hunt
 * adds what is needed to play it (start code, games, cards, printables) and lists what is still to do; a blueprint does not.
 */
export function PlanPage({ kind, planId }: { kind: PlanKind; planId: string }) {
  const t = useT()
  const loaded = usePlan(kind, planId)

  if (loaded.state === 'loading') return <Loading />
  if (loaded.state === 'error') return <ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} />

  return (
    <PlanKindProvider kind={kind}>
      <PlanBody key={loaded.data.id} plan={loaded.data} onChanged={loaded.reload} />
    </PlanKindProvider>
  )
}

function PlanBody({ plan, onChanged }: { plan: Plan; onChanged: () => void }) {
  // Roles and items are edited in the panel next to the graph and save themselves; the graph, the outline and the
  // panels all read this one copy, so a change shows everywhere at once.
  const definitions = useDefinitions(plan)
  const [selection, setSelection] = useState<Selection | null>(null)
  // The rules save themselves, and the locks on the connections suggest the flags the rules use, so the plan holds them.
  const api = useApi()
  const rules = useAutosave<RuleSet>(plan.rules ?? {}, async (next) => {
    await api.setRules(plan, next)
    onChanged()
  })
  const flags = flagNames(rules.value, plan.connections.map((c) => c.unlockWhen))

  const checks = (
    <ChecksSection
      plan={plan}
      onShow={(issue) => {
        const target = blockTarget(plan, issue)
        if (target) navigate(target)
        else setSelection(selectionFor(issue))
      }}
    />
  )

  return (
    <div className="flex flex-col gap-8">
      <PlanDetails plan={plan} />
      {plan.kind === 'hunt' && checks}
      <FlowSection plan={plan} definitions={definitions} onChanged={onChanged} selected={selection} onSelect={setSelection} flags={flags} />
      <RulesSection
        rules={rules}
        flags={flags}
        refs={planRefs({ scenes: plan.scenes, items: definitions.items, characters: definitions.characters })}
      />
      {plan.kind === 'blueprint' && checks}
      {plan.kind === 'blueprint' && plan.mine !== false && <BlueprintSettings blueprint={plan} onChanged={onChanged} />}
      {plan.kind === 'hunt' && <HuntFragmentSections hunt={plan} onChanged={onChanged} />}
      {plan.kind === 'hunt' && <HuntPlaySections hunt={plan} onChanged={onChanged} />}
      <DeletePlan plan={plan} />
    </div>
  )
}

function PlanDetails({ plan }: { plan: Plan }) {
  const api = useApi()
  const t = useT()
  const initial: PlanInput = { title: plan.title, description: plan.description, language: plan.language }
  const { value, update, status, error, saveNow } = useAutosave<PlanInput>(initial, async (input) => {
    await api.updatePlan(plan, input)
  })

  return (
    <div className="flex flex-col gap-4">
      <Link to="/" className="text-sm text-teal-700 hover:underline">← {t('plan.back')}</Link>
      <div className="sticky top-0 z-10 -mx-4 flex items-center justify-between gap-4 border-b border-slate-200 bg-slate-50/95 px-4 py-3 backdrop-blur">
        <h1 className="truncate text-2xl font-bold text-slate-900">{value.title || t('common.untitled')}</h1>
        <SaveBar status={status} onSave={() => void saveNow()} />
      </div>
      {plan.kind === 'blueprint' && <p className="rounded-md bg-slate-100 p-3 text-sm text-slate-700">{t('plan.blueprintNote')}</p>}
      {plan.kind === 'blueprint' && plan.isPublic && <p className="rounded-md bg-teal-50 p-3 text-sm text-teal-900">{t('plan.public')}</p>}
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

/** The page of the block (or scene) a to-do issue is about, so the author lands on what is empty. Null for issues about the graph. */
function blockTarget(plan: Plan, issue: ValidationIssue): string | null {
  if (issue.code === 'hunt.field.missing' && issue.subject && issue.parameters?.scene) {
    return `${planPath(plan)}/scenes/${issue.parameters.scene}/blocks/${issue.subject}`
  }
  if (issue.code === 'hunt.start.no-role-picker' && issue.subject) return `${planPath(plan)}/scenes/${issue.subject}`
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

/**
 * What the validator finds. It looks again whenever the plan was saved, and on request. For a hunt this is also the
 * to-do list: pictures still empty, answers not filled in, no way to choose a role.
 */
function ChecksSection({ plan, onShow }: { plan: Plan; onShow: (issue: ValidationIssue) => void }) {
  const api = useApi()
  const t = useT()
  const checks = useLoad(() => api.validatePlan(plan), `${plan.kind}:${plan.id}:${plan.updatedAt}`)
  const hunt = plan.kind === 'hunt'
  return (
    <div>
      <SectionTitle help={t('check.help')} action={<Button onClick={checks.reload}>{t('check.again')}</Button>}>
        {t(hunt ? 'hunt.checks' : 'check.title')}
      </SectionTitle>
      {checks.state === 'loading' && <Loading />}
      {checks.state === 'error' && <ErrorBanner error={checks.error} title={t('common.loadFailed')} onRetry={checks.reload} />}
      {checks.state === 'ready' && (
        <ValidationList
          issues={checks.data}
          sceneTitle={(id) => plan.scenes.find((s) => s.id === id)?.title || t('common.untitled')}
          emptyText={hunt ? t('hunt.ready') : undefined}
          onShow={onShow}
        />
      )}
    </div>
  )
}

function DeletePlan({ plan }: { plan: Plan }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  return (
    <div className="border-t border-slate-200 pt-4">
      {action.error && <div className="mb-3"><ErrorBanner error={action.error} /></div>}
      <ConfirmButton
        disabled={action.busy}
        onConfirm={() => void action.run(async () => {
          await api.deletePlan(plan)
          navigate('/')
        })}
      >
        {t(plan.kind === 'hunt' ? 'hunt.delete' : 'plan.delete')}
      </ConfirmButton>
    </div>
  )
}
