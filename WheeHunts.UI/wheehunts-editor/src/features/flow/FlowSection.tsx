import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Plan, PlanRef } from '../../api/types'
import { Button, ErrorBanner, SectionTitle } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useT } from '../../i18n/I18n'
import type { Definitions } from '../plans/useDefinitions'
import { planPath } from '../plans/usePlan'
import { planRefs } from '../rules/refs'
import { ConnectionPanel } from './ConnectionPanel'
import { ItemPanel } from './ItemPanel'
import { NewSceneDialog } from './NewSceneDialog'
import { PlanOutline } from './PlanOutline'
import { RolePanel } from './RolePanel'
import { SceneGraph, type Selection } from './SceneGraph'
import { ScenePanel } from './ScenePanel'

interface Props {
  plan: PlanRef & Pick<Plan, 'scenes' | 'connections' | 'startSceneId'>
  /** The roles and items as they are being edited, and what changes them. They save themselves. */
  definitions: Definitions
  /** Called after anything changed on the server, so the page loads the plan (and its checks) again. */
  onChanged: () => void
  /** The scene, connection, role or item shown in detail. The page owns it, so the checks list can point at one too. */
  selected: Selection | null
  onSelect: (selection: Selection | null) => void
  /** Flag names the rules already use, offered when a lock asks for a flag. */
  flags?: string[]
}

/** A save error shows on the role or item it was about, or when it was about the list as a whole. */
const errorFor = (error: ApiError | null, index: number) => (error && (error.blockIndex === index || error.blockIndex === null) ? error : null)

/**
 * Where the plan is made and edited. The plan is a graph: scenes are boxes, connections are arrows. "New scene" opens
 * a dialog for the name; click a scene or an arrow to see it and change it; "Connect scenes" lets you click one scene
 * and then another to join them. The drawer beside the graph is an outline of the whole plan (scenes, roles, items and
 * connections), closed until it is wanted. Whatever is chosen, in the picture or in the outline, opens in the panel
 * under the graph, where it is edited.
 */
export function FlowSection({ plan, definitions, onChanged, selected, onSelect, flags }: Props) {
  const api = useApi()
  const t = useT()
  const [connecting, setConnecting] = useState(false)
  const [from, setFrom] = useState<string | null>(null)
  const [drawerOpen, setDrawerOpen] = useState(false)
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

  const stopConnecting = () => { setConnecting(false); setFrom(null) }
  const blank = (title: string) => ({ title, description: null, medium: 'Virtual' as const, place: null })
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

  return (
    <div>
      <SectionTitle
        action={
          <div className="flex flex-wrap gap-2">
            <Button variant="primary" onClick={openCreating}>{t('scene.new')}</Button>
            <Button variant={connecting ? 'primary' : 'secondary'} aria-pressed={connecting} disabled={plan.scenes.length < 2}
              onClick={() => (connecting ? stopConnecting() : setConnecting(true))}>
              {connecting ? t('flow.connect.stop') : t('flow.connect')}
            </Button>
          </div>
        }
        help={t('flow.help')}
      >
        {t('flow.title')}
      </SectionTitle>

      <NewSceneDialog open={creating} onClose={() => setCreating(false)} onCreate={createScene} busy={creation.busy} error={creation.error} />

      <div className="flex flex-col gap-4 md:flex-row md:items-start">
        <div className="min-w-0 flex-1">
          {connecting && (
            <p role="status" className="mb-3 rounded-md bg-teal-50 p-3 text-sm text-teal-900">
              {from === null ? t('flow.connect.pickFrom') : t('flow.connect.pickTo', { from: titleOf(from) })}
            </p>
          )}
          {action.error && <div className="mb-3"><ErrorBanner error={action.error} /></div>}

          {plan.scenes.length === 0
            ? <p className="text-sm text-slate-500">{t('plan.noScenes')}</p>
            : (
              <SceneGraph
                scenes={plan.scenes}
                connections={plan.connections}
                startSceneId={plan.startSceneId}
                selected={selected}
                connectingFrom={from}
                onSelectScene={clickScene}
                onSelectConnection={(id) => choose({ kind: 'connection', id })}
              />
            )}

          <div className="mt-4">
            {connection && (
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
            )}

            {scene && (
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
                onAddAfter={(title) => void sceneSaving.run(async () => {
                  const created = await api.addScene(plan, blank(title))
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
            )}

            {role && (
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
            )}

            {item && (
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
            )}
          </div>
        </div>

        <PlanOutline
          basePath={planPath(plan)}
          scenes={plan.scenes}
          connections={plan.connections}
          characters={definitions.characters}
          items={definitions.items}
          startSceneId={plan.startSceneId}
          selected={selected}
          open={drawerOpen}
          onToggle={() => setDrawerOpen((open) => !open)}
          onSelect={choose}
          onAddScene={openCreating}
          onAddRole={() => { const id = definitions.addRole(); stopConnecting(); setFresh(id); onSelect({ kind: 'role', id }) }}
          onAddItem={() => { const id = definitions.addItem(); stopConnecting(); setFresh(id); onSelect({ kind: 'item', id }) }}
          onAddConnection={() => { setConnecting(true); setFrom(null) }}
          canAddConnection={plan.scenes.length >= 2}
        />
      </div>
    </div>
  )
}
