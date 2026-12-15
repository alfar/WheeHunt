import { XMarkIcon } from '@heroicons/react/24/outline'
import { useState, type ReactNode } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Plan, PlanRef } from '../../api/types'
import { HelpIcon } from '../../components/HelpIcon'
import { Button, ErrorBanner } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useT } from '../../i18n/I18n'
import type { Definitions } from '../plans/useDefinitions'
import { planPath } from '../plans/usePlan'
import { planRefs } from '../rules/refs'
import { Tour, TourButton } from '../tour/Tour'
import type { TourId } from '../tour/tourStore'
import { ConnectionPanel } from './ConnectionPanel'
import { ItemPanel } from './ItemPanel'
import { NewSceneDialog } from './NewSceneDialog'
import { PlanOutline } from './PlanOutline'
import { RolePanel } from './RolePanel'
import { SceneGraph, type Selection } from './SceneGraph'
import { ScenePanel } from './ScenePanel'

interface Props {
  plan: PlanRef & Pick<Plan, 'scenes' | 'connections' | 'startSceneId'>
  /** The name of the hunt or blueprint, shown as the root of the tree. */
  title: string
  /** What the root of the tree opens, written under its name ("Hunt settings"). */
  rootCaption: string
  /** The roles and items as they are being edited, and what changes them. They save themselves. */
  definitions: Definitions
  /** How many rules the plan has, for the Rules row in the tree. */
  ruleCount: number
  /** Called after anything changed on the server, so the page loads the plan (and its checks) again. */
  onChanged: () => void
  /** What is shown in the panel. The page owns it, so the checks list can point at something too. `null` closes the panel. */
  selected: Selection | null
  onSelect: (selection: Selection | null) => void
  /** Flag names the rules already use, offered when a lock asks for a flag. */
  flags?: string[]
  /** Scenes with something to look at: they get an orange dot, in the tree and on the map. */
  issueScenes?: ReadonlySet<string>
  /** What the panel shows for the two choices that are not drawn here: the plan's own settings, and the rules. */
  planPanel: ReactNode
  rulesPanel: ReactNode
  /** Opens the list of blueprints to add. Hunts only: a blueprint does not offer it. */
  onOpenBlueprints?: () => void
}

/** A save error shows on the role or item it was about, or when it was about the list as a whole. */
const errorFor = (error: ApiError | null, index: number) => (error && (error.blockIndex === index || error.blockIndex === null) ? error : null)

/**
 * Where the plan is made and edited, on one screen: a tree of everything in it on the left, the scene map in the
 * middle and a panel on the right for whatever is chosen (closed when nothing is). The plan is a graph: scenes are
 * boxes, connections are arrows. "New scene" opens a dialog for the name; click a scene or an arrow to see it and
 * change it; "Connect scenes" lets you click one scene and then another to join them. Whatever is chosen, in the picture
 * or in the tree, opens in the panel, where it is edited. The rules are wide, so their panel is too.
 */
export function FlowSection({
  plan, title, rootCaption, definitions, ruleCount, onChanged, selected, onSelect, flags, issueScenes, planPanel, rulesPanel, onOpenBlueprints,
}: Props) {
  const api = useApi()
  const t = useT()
  const [connecting, setConnecting] = useState(false)
  const [from, setFrom] = useState<string | null>(null)
  const [creating, setCreating] = useState(false)
  // A role or item that was just made gets the cursor in its name.
  const [fresh, setFresh] = useState<string | null>(null)
  const action = useAction()
  const creation = useAction()
  const sceneSaving = useAction()
  const connectionSaving = useAction()

  const titleOf = (id: string) => plan.scenes.find((s) => s.id === id)?.title || t('common.untitled')
  const connection = selected?.kind === 'connection' ? plan.connections.find((c) => c.id === selected.id) : undefined
  const scene = selected?.kind === 'scene' ? plan.scenes.find((s) => s.id === selected.id) : undefined
  const roleIndex = selected?.kind === 'role' ? definitions.characters.findIndex((c) => c.id === selected.id) : -1
  const itemIndex = selected?.kind === 'item' ? definitions.items.findIndex((i) => i.id === selected.id) : -1
  const role = roleIndex >= 0 ? definitions.characters[roleIndex] : undefined
  const item = itemIndex >= 0 ? definitions.items[itemIndex] : undefined

  // Each kind of panel has its own tour, offered the first time that kind opens (the plan's own settings have none).
  const panelTour: TourId | null = selected?.kind === 'rules' ? 'rulesPanel'
    : connection ? 'connectionPanel'
      : scene ? 'scenePanel'
        : role ? 'rolePanel'
          : item ? 'itemPanel' : null

  const stopConnecting = () => { setConnecting(false); setFrom(null) }
  const blank = (name: string) => ({ title: name, description: null, medium: 'Virtual' as const, place: null })
  const choose = (selection: Selection | null) => { stopConnecting(); setFresh(null); onSelect(selection) }

  const openCreating = () => { creation.reset(); setCreating(true) }

  const createScene = (name: string, description: string | null) => void creation.run(async () => {
    const created = await api.addScene(plan, { ...blank(name), description })
    setCreating(false)
    onSelect({ kind: 'scene', id: created.id })
    onChanged()
  })

  const clickScene = (id: string) => {
    if (!connecting) {
      choose({ kind: 'scene', id })
      return
    }

    if (from === null) {
      setFrom(id)
    } else if (from === id) {
      setFrom(null)
    } else {
      void action.run(async () => {
        const created = await api.connect(plan, from, id, false)
        stopConnecting()
        onSelect({ kind: 'connection', id: created.id })
        onChanged()
      })
    }
  }

  // What the panel shows. Anything that has no panel (a scene that was just deleted) leaves it closed.
  const panel = (() => {
    if (selected?.kind === 'plan') return planPanel
    if (selected?.kind === 'rules') return rulesPanel
    if (connection) {
      return (
        <ConnectionPanel
          // A fresh form whenever the saved settings change, so it never shows stale text.
          key={`${connection.id}:${connection.enforced}:${JSON.stringify(connection.unlockWhen ?? null)}`}
          connection={connection}
          refs={planRefs({ scenes: plan.scenes, items: definitions.items, characters: definitions.characters })}
          flags={flags}
          fromTitle={titleOf(connection.fromSceneId)}
          toTitle={titleOf(connection.toSceneId)}
          busy={connectionSaving.busy}
          error={connectionSaving.error}
          onSave={(settings) => void connectionSaving.run(async () => {
            await api.updateConnection(plan, connection.id, settings)
            onChanged()
          })}
          onDelete={() => void connectionSaving.run(async () => {
            await api.disconnect(plan, connection.id)
            onSelect(null)
            onChanged()
          })}
        />
      )
    }
    if (scene) {
      return (
        <ScenePanel
          key={`${scene.id}:${scene.title}:${scene.medium}:${scene.place}:${scene.description}`}
          basePath={planPath(plan)}
          scene={scene}
          isStart={plan.startSceneId === scene.id}
          busy={sceneSaving.busy}
          error={sceneSaving.error}
          onSave={(input) => void sceneSaving.run(async () => {
            await api.updateScene(plan, scene.id, input)
            onChanged()
          })}
          onMakeStart={() => void sceneSaving.run(async () => {
            await api.setStartScene(plan, scene.id)
            onChanged()
          })}
          onAddAfter={(name) => void sceneSaving.run(async () => {
            const created = await api.addScene(plan, blank(name))
            await api.connect(plan, scene.id, created.id, false)
            onSelect({ kind: 'scene', id: created.id })
            onChanged()
          })}
          onDelete={() => void sceneSaving.run(async () => {
            await api.removeScene(plan, scene.id)
            definitions.sceneRemoved(scene.id) // roles and items that started there start nowhere
            onSelect(null)
            onChanged()
          })}
        />
      )
    }
    if (role) {
      return (
        <RolePanel
          key={role.id}
          role={role}
          otherIds={definitions.characters.filter((c) => c !== role).map((c) => c.id)}
          scenes={plan.scenes}
          save={definitions.charactersSave}
          error={errorFor(definitions.charactersSave.error, roleIndex)}
          autoFocusName={fresh === role.id}
          onChange={(next) => {
            definitions.changeRole(role.id, next)
            if (next.id !== role.id) onSelect({ kind: 'role', id: next.id }) // the panel follows the new id
          }}
          onDelete={() => { definitions.removeRole(role.id); onSelect(null) }}
        />
      )
    }
    if (item) {
      return (
        <ItemPanel
          key={item.id}
          item={item}
          otherIds={definitions.items.filter((i) => i !== item).map((i) => i.id)}
          scenes={plan.scenes}
          characters={definitions.characters}
          save={definitions.itemsSave}
          error={errorFor(definitions.itemsSave.error, itemIndex)}
          autoFocusName={fresh === item.id}
          onChange={(next) => {
            definitions.changeItem(item.id, next)
            if (next.id !== item.id) onSelect({ kind: 'item', id: next.id })
          }}
          onDelete={() => { definitions.removeItem(item.id); onSelect(null) }}
        />
      )
    }
    return null
  })()

  return (
    <div className="flex h-full min-h-0">
      <div data-tour="editor-outline" className="w-72 shrink-0">
        <PlanOutline
          basePath={planPath(plan)}
          title={title}
          rootCaption={rootCaption}
          scenes={plan.scenes}
          connections={plan.connections}
          characters={definitions.characters}
          items={definitions.items}
          ruleCount={ruleCount}
          startSceneId={plan.startSceneId}
          issueScenes={issueScenes}
          selected={selected}
          onSelect={choose}
          onAddScene={openCreating}
          onAddRole={() => { const id = definitions.addRole(); stopConnecting(); setFresh(id); onSelect({ kind: 'role', id }) }}
          onAddItem={() => { const id = definitions.addItem(); stopConnecting(); setFresh(id); onSelect({ kind: 'item', id }) }}
          onAddConnection={() => { setConnecting(true); setFrom(null) }}
          canAddConnection={plan.scenes.length >= 2}
        />
      </div>

      <section
        aria-label={t('flow.mapTitle')}
        data-tour="editor-map"
        // A click on the empty background closes the panel, like clicking away from a selection.
        onClick={(e) => { if (e.target === e.currentTarget) choose(null) }}
        className="flex min-w-0 flex-1 flex-col gap-4 overflow-auto p-5"
      >
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2">
            <h1 className="text-xl font-semibold text-slate-900">{t('flow.mapTitle')}</h1>
            <HelpIcon topic={t('flow.mapTitle')}>{t('flow.help')}</HelpIcon>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button data-tour="editor-connect" variant={connecting ? 'primary' : 'secondary'} aria-pressed={connecting} disabled={plan.scenes.length < 2}
              onClick={() => (connecting ? stopConnecting() : setConnecting(true))}>
              {connecting ? t('flow.connect.stop') : t('flow.connect')}
            </Button>
            {onOpenBlueprints && <Button data-tour="editor-blueprints" onClick={onOpenBlueprints}>{t('workspace.bar.blueprints')}</Button>}
            <Button data-tour="editor-new-scene" variant="primary" onClick={openCreating}>{t('scene.new')}</Button>
          </div>
        </div>

        <NewSceneDialog open={creating} onClose={() => setCreating(false)} onCreate={createScene} busy={creation.busy} error={creation.error} />

        {connecting && (
          <p role="status" className="rounded-md bg-teal-50 p-3 text-sm text-teal-900">
            {from === null ? t('flow.connect.pickFrom') : t('flow.connect.pickTo', { from: titleOf(from) })}
          </p>
        )}
        {action.error && <ErrorBanner error={action.error} />}

        {plan.scenes.length === 0
          ? <p className="text-sm text-slate-500">{t('plan.noScenes')}</p>
          : (
            <SceneGraph
              scenes={plan.scenes}
              connections={plan.connections}
              startSceneId={plan.startSceneId}
              selected={selected}
              issueScenes={issueScenes}
              connectingFrom={from}
              onSelectScene={clickScene}
              onSelectConnection={(id) => choose({ kind: 'connection', id })}
            />
          )}
      </section>

      {panel && (
        <aside
          aria-label={t(selected?.kind === 'rules' ? 'outline.group.rules' : 'workspace.panel')}
          // The rules editor is a wide form; everything else fits a narrow column.
          className={`shrink-0 overflow-y-auto border-l border-slate-200 bg-white p-4 ${selected?.kind === 'rules' ? 'w-[36rem]' : 'w-96'}`}
        >
          <div className="mb-2 flex items-center justify-end gap-1">
            {panelTour && (
              <>
                <TourButton id={panelTour} />
                <Tour key={panelTour} id={panelTour} />
              </>
            )}
            <Button variant="ghost" aria-label={t('workspace.closePanel')} title={t('workspace.closePanel')} onClick={() => choose(null)}>
              <XMarkIcon className="size-4" aria-hidden="true" />
            </Button>
          </div>
          {panel}
        </aside>
      )}
    </div>
  )
}
