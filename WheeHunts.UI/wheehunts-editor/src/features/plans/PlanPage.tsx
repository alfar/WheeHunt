import { useMemo, useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { Plan, PlanInput, PlanKind, RuleSet, ValidationIssue } from '../../api/types'
import { Dialog } from '../../components/Dialog'
import { Button, ConfirmButton, ErrorBanner, Loading, SaveBar, SectionTitle, TextArea, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave, type Autosave } from '../../hooks/useAutosave'
import { useLoad, type Loaded } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { FlowSection } from '../flow/FlowSection'
import { scenesWithIssues } from '../flow/issues'
import type { Selection } from '../flow/SceneGraph'
import { ValidationList } from '../flow/ValidationList'
import { Tour, TourButton } from '../tour/Tour'
import { flagNames } from '../rules/conditions'
import { planRefs, type PlanRefs } from '../rules/refs'
import { RulesEditor } from '../rules/RulesEditor'
import { BlueprintSettings } from './BlueprintSettings'
import { AddBlueprintSection, LiftSection } from './HuntFragments'
import { HuntPlaySections, type PlayTab } from './HuntSections'
import { PlanKindProvider } from './PlanKindContext'
import { useDefinitions } from './useDefinitions'
import { planPath, usePlan } from './usePlan'
import { ArrowLeftIcon, GlobeAltIcon, LockClosedIcon } from '@heroicons/react/24/outline'
import { PlayIcon } from '@heroicons/react/24/solid'

/**
 * The page where a hunt or a blueprint is edited. They are the same page: a tree of the plan, the scene map and a panel
 * for what is chosen. A hunt adds what is needed to play it (Play) and lists what is still to do (Check); a blueprint
 * does not play, and is published from Share.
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

type DialogName = 'check' | 'play' | 'share' | 'blueprints'

/** Until the checks have loaded: one list, so what is worked out from it is not worked out again on every render. */
const noIssues: ValidationIssue[] = []

function PlanBody({ plan, onChanged }: { plan: Plan; onChanged: () => void }) {
  const api = useApi()
  const t = useT()
  // Roles and items are edited in the panel and save themselves; the map, the tree and the panels all read this one
  // copy, so a change shows everywhere at once.
  const definitions = useDefinitions(plan)
  const [selection, setSelection] = useState<Selection | null>(null)
  const [dialog, setDialog] = useState<DialogName | null>(null)
  const [playTab, setPlayTab] = useState<PlayTab>('games')

  // The rules save themselves, and the locks on the connections suggest the flags the rules use, so the plan holds them.
  const rules = useAutosave<RuleSet>(plan.rules ?? {}, async (next) => {
    await api.setRules(plan, next)
    onChanged()
  })
  const flags = flagNames(rules.value, plan.connections.map((c) => c.unlockWhen))

  // The title is edited in the settings panel and shown in the bar, so the page holds it.
  const initial: PlanInput = { title: plan.title, description: plan.description, language: plan.language }
  const details = useAutosave<PlanInput>(initial, async (input) => {
    await api.updatePlan(plan, input)
  })

  // What the validator finds. It looks again whenever the plan was saved, and on request. For a hunt this is also the
  // to-do list: pictures still empty, answers not filled in, no way to choose a role.
  const checks = useLoad(() => api.validatePlan(plan), `${plan.kind}:${plan.id}:${plan.updatedAt}`)
  const issues = checks.state === 'ready' ? checks.data : noIssues
  const issueScenes = useMemo(() => scenesWithIssues(issues, plan.connections), [issues, plan.connections])

  const hunt = plan.kind === 'hunt'
  const own = plan.kind === 'blueprint' && plan.mine !== false
  const sceneTitle = (id: string) => plan.scenes.find((s) => s.id === id)?.title || t('common.untitled')

  const show = (issue: ValidationIssue) => {
    setDialog(null)
    const target = blockTarget(plan, issue)
    if (target) navigate(target)
    else setSelection(selectionFor(issue))
  }

  return (
    <div className="flex h-full min-h-0 flex-1 flex-col">
      <Tour id="editor" />
      <PlanBar
        plan={plan}
        title={details.value.title}
        status={details}
        issueCount={issues.length}
        canShare={hunt || own}
        onOpen={setDialog}
      />

      <FlowSection
        plan={plan}
        title={details.value.title}
        rootCaption={t(hunt ? 'workspace.settings.hunt' : 'workspace.settings.blueprint')}
        definitions={definitions}
        ruleCount={rules.value.interactions?.length ?? 0}
        onChanged={onChanged}
        selected={selection}
        onSelect={setSelection}
        flags={flags}
        issueScenes={issueScenes}
        onOpenBlueprints={hunt ? () => setDialog('blueprints') : undefined}
        planPanel={<PlanSettings plan={plan} details={details} />}
        rulesPanel={(
          <RulesSection
            rules={rules}
            flags={flags}
            refs={planRefs({ scenes: plan.scenes, items: definitions.items, characters: definitions.characters })}
          />
        )}
      />

      <Dialog open={dialog === 'check'} onClose={() => setDialog(null)} title={t(hunt ? 'hunt.checks' : 'check.title')}>
        <ChecksBody plan={plan} checks={checks} sceneTitle={sceneTitle} onShow={show} />
      </Dialog>

      {plan.kind === 'hunt' && (
        <Dialog open={dialog === 'play'} onClose={() => setDialog(null)} title={t('workspace.play.title')} size="xl">
          <div className="-mt-2 flex items-start justify-between gap-4">
            <p className="text-sm text-slate-600">{t('workspace.play.intro')}</p>
            <TourButton id="play" className="shrink-0" />
          </div>
          <Tour id="play" />
          <PlayTabs tab={playTab} onTab={setPlayTab} />
          <HuntPlaySections hunt={plan} tab={playTab} onChanged={onChanged} />
          <p role="status" className="border-t border-slate-200 pt-3 text-sm text-slate-600">
            {issues.length > 0 ? t('workspace.play.todo', { count: issues.length }) : t('hunt.ready')}
          </p>
        </Dialog>
      )}

      {canShareDialog(plan) && (
        <Dialog
          open={dialog === 'share'}
          onClose={() => setDialog(null)}
          title={t(hunt ? 'workspace.share.title.hunt' : 'workspace.share.title.blueprint')}
          size="xl"
        >
          <div className="-mt-2 flex justify-end"><TourButton id="share" /></div>
          <Tour id="share" />
          {plan.kind === 'hunt'
            ? <LiftSection hunt={plan} initialScene={selection?.kind === 'scene' ? selection.id : null} />
            : <BlueprintSettings blueprint={plan} onChanged={onChanged} />}
        </Dialog>
      )}

      {plan.kind === 'hunt' && (
        <Dialog open={dialog === 'blueprints'} onClose={() => setDialog(null)} title={t('workspace.blueprints.title')} size="xl">
          <p className="-mt-2 text-sm text-slate-600">{t('workspace.blueprints.intro')}</p>
          <AddBlueprintSection hunt={plan} onChanged={onChanged} />
        </Dialog>
      )}
    </div>
  )
}

const canShareDialog = (plan: Plan) => plan.kind === 'hunt' || plan.mine !== false

/** The bar above the editor: where you are, how it is saved, and the four things you do with the whole plan. */
function PlanBar({ plan, title, status, issueCount, canShare, onOpen }: {
  plan: Plan
  title: string
  status: Autosave<PlanInput>
  issueCount: number
  canShare: boolean
  onOpen: (dialog: DialogName) => void
}) {
  const t = useT()
  const hunt = plan.kind === 'hunt'
  return (
    <div className="flex shrink-0 flex-wrap items-center gap-3 border-b border-slate-200 bg-white px-4 py-2">
      <Link to={hunt ? '/hunts' : '/blueprints'} className="inline-flex items-center gap-1 text-sm text-teal-700 hover:underline"><ArrowLeftIcon className="size-4" aria-hidden="true" />{t(hunt ? 'plan.back' : 'plan.back.blueprints')}</Link>
      <h1 className="min-w-0 flex-1 truncate text-lg font-semibold text-slate-900">{title || t('common.untitled')}</h1>
      <SaveBar status={status.status} onSave={() => void status.saveNow()} />
      <TourButton id="editor" />
      <Button data-tour="editor-check" onClick={() => onOpen('check')}>
        {t(hunt ? 'workspace.bar.check.hunt' : 'workspace.bar.check.blueprint')}
        {issueCount > 0 && <span className="rounded-full bg-amber-600 px-1.5 text-xs text-white">{issueCount}</span>}
      </Button>
      {hunt && <Button data-tour="editor-play" variant="primary" onClick={() => onOpen('play')}><PlayIcon className="size-4" aria-hidden="true" />{t('workspace.bar.play')}</Button>}
      {canShare && (
        <Button
          data-tour="editor-share"
          onClick={() => onOpen('share')}
          // A blueprint shows whether it is public or private; a hunt is always private.
          title={plan.kind === 'blueprint' ? t(plan.isPublic ? 'workspace.share.public' : 'workspace.share.private') : undefined}
        >
          {plan.kind === 'blueprint' && <VisibilityIcon isPublic={plan.isPublic === true} />}
          {t('workspace.bar.share')}
        </Button>
      )}
    </div>
  )
}

/** A globe for a public blueprint and a padlock for a private one. The tooltip on the button says it in words. */
function VisibilityIcon({ isPublic }: { isPublic: boolean }) {
  const t = useT();
  return (
    isPublic
      ? <GlobeAltIcon className="size-5 mr-1.5 text-teal-700" aria-hidden="true" aria-label={t('workspace.share.public')} />
      : <LockClosedIcon className="size-5 mr-1.5 text-slate-400" aria-hidden="true" aria-label={t('workspace.share.private')} />
  )
}

function PlayTabs({ tab, onTab }: { tab: PlayTab; onTab: (tab: PlayTab) => void }) {
  const t = useT()
  const tabs: PlayTab[] = ['games', 'print']
  return (
    <div role="tablist" data-tour="play-tabs" className="flex gap-6 border-b border-slate-200">
      {tabs.map((name) => (
        <button
          key={name}
          type="button"
          role="tab"
          aria-selected={tab === name}
          onClick={() => onTab(name)}
          className="-mb-px border-b-2 border-transparent px-1 py-2 text-sm text-slate-600 hover:text-teal-800 aria-selected:border-teal-700 aria-selected:font-semibold aria-selected:text-teal-800"
        >
          {t(`workspace.play.${name}`)}
        </button>
      ))}
    </div>
  )
}

/** The settings of the plan itself: shown in the panel when the root of the tree is chosen. */
function PlanSettings({ plan, details }: { plan: Plan; details: Autosave<PlanInput> }) {
  const t = useT()
  const { value, update, error } = details
  return (
    <div className="flex flex-col gap-4">
      <h2 className="text-lg font-semibold text-slate-900">{t(plan.kind === 'hunt' ? 'workspace.settings.hunt' : 'workspace.settings.blueprint')}</h2>
      {plan.kind === 'blueprint' && <p className="rounded-md bg-slate-100 p-3 text-sm text-slate-700">{t('plan.blueprintNote')}</p>}
      {plan.kind === 'blueprint' && plan.isPublic && <p className="rounded-md bg-teal-50 p-3 text-sm text-teal-900">{t('plan.public')}</p>}
      <TextInput label={t('plans.titleLabel')} value={value.title} onChange={(e) => update({ ...value, title: e.target.value })} />
      <TextArea
        label={t('plans.descriptionLabel')}
        rows={3}
        value={value.description ?? ''}
        onChange={(e) => update({ ...value, description: e.target.value || null })}
      />
      {error && <ErrorBanner error={error} />}
      <DeletePlan plan={plan} />
    </div>
  )
}

/** What an issue points at on the map: the scene itself, or the connection a lock is on (found by its scenes). */
function selectionFor(issue: ValidationIssue): Selection | null {
  if ((issue.code === 'scene.unreachable' || issue.code.startsWith('qrpieces.')) && issue.subject) return { kind: 'scene', id: issue.subject }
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

/** What the validator finds, as the content of the Check dialog. For a hunt it is the to-do list. */
function ChecksBody({ plan, checks, sceneTitle, onShow }: {
  plan: Plan
  checks: Loaded<ValidationIssue[]> & { reload: () => void }
  sceneTitle: (id: string) => string
  onShow: (issue: ValidationIssue) => void
}) {
  const t = useT()
  const hunt = plan.kind === 'hunt'
  return (
    <div className="flex flex-col gap-3">
      <div className="flex justify-end"><Button onClick={checks.reload}>{t('check.again')}</Button></div>
      {checks.state === 'loading' && <Loading />}
      {checks.state === 'error' && <ErrorBanner error={checks.error} title={t('common.loadFailed')} onRetry={checks.reload} />}
      {checks.state === 'ready' && (
        <ValidationList issues={checks.data} sceneTitle={sceneTitle} emptyText={hunt ? t('hunt.ready') : undefined} onShow={onShow} />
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
          navigate(plan.kind === 'hunt' ? '/hunts' : '/blueprints')
        })}
      >
        {t(plan.kind === 'hunt' ? 'hunt.delete' : 'plan.delete')}
      </ConfirmButton>
    </div>
  )
}
