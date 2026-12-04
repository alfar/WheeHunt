import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { Blueprint } from '../../api/types'
import { Button, Card, ErrorBanner, SectionTitle } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useT } from '../../i18n/I18n'
import { Link } from '../../router'
import { ConnectionPanel } from './ConnectionPanel'
import { SceneGraph, type Selection } from './SceneGraph'

interface Props {
  plan: Pick<Blueprint, 'id' | 'scenes' | 'connections' | 'startSceneId'>
  /** Called after anything changed on the server, so the page loads the plan (and its checks) again. */
  onChanged: () => void
  /** The scene or connection shown in detail. The page owns it, so the checks list can point at one too. */
  selected: Selection | null
  onSelect: (selection: Selection | null) => void
}

/**
 * The plan as a graph: scenes are boxes, connections are arrows. Click a scene or an arrow to see what it is and
 * change it; "Connect scenes" lets you click one scene and then another to join them. The list below the picture
 * has the same connections as buttons, for those who do not use the picture.
 */
export function FlowSection({ plan, onChanged, selected, onSelect }: Props) {
  const api = useApi()
  const t = useT()
  const [connecting, setConnecting] = useState(false)
  const [from, setFrom] = useState<string | null>(null)
  const action = useAction()
  const saving = useAction()

  const titleOf = (id: string) => plan.scenes.find((s) => s.id === id)?.title || t('common.untitled')
  const connection = selected?.kind === 'connection' ? plan.connections.find((c) => c.id === selected.id) : undefined
  const scene = selected?.kind === 'scene' ? plan.scenes.find((s) => s.id === selected.id) : undefined

  const stopConnecting = () => { setConnecting(false); setFrom(null) }

  const clickScene = (id: string) => {
    if (!connecting) {
      onSelect({ kind: 'scene', id })
      return
    }

    if (from === null) {
      setFrom(id)
    } else if (from === id) {
      setFrom(null)
    } else {
      void action.run(async () => {
        const created = await api.connect(plan.id, from, id, false)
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
          <Button variant={connecting ? 'primary' : 'secondary'} aria-pressed={connecting} disabled={plan.scenes.length < 2}
            onClick={() => (connecting ? stopConnecting() : setConnecting(true))}>
            {connecting ? t('flow.connect.stop') : t('flow.connect')}
          </Button>
        }
      >
        {t('flow.title')}
      </SectionTitle>
      <p className="mb-3 text-sm text-slate-500">{t('flow.help')}</p>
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
            onSelectConnection={(id) => { stopConnecting(); onSelect({ kind: 'connection', id }) }}
          />
        )}

      {plan.connections.length > 0 && (
        <ul className="mt-3 flex flex-wrap gap-2" aria-label={t('flow.connections')}>
          {plan.connections.map((c) => (
            <li key={c.id}>
              <button
                type="button"
                aria-pressed={selected?.kind === 'connection' && selected.id === c.id}
                onClick={() => { stopConnecting(); onSelect({ kind: 'connection', id: c.id }) }}
                className="rounded-full border border-slate-300 bg-white px-3 py-1 text-sm hover:border-teal-600 aria-pressed:border-teal-600 aria-pressed:bg-teal-50"
              >
                {titleOf(c.fromSceneId)} → {titleOf(c.toSceneId)}
                {c.enforced && <span className="ml-2 text-xs text-slate-500">{c.unlockWhen ? `🔒 ${t('flow.locked')}` : t('flow.enforced.short')}</span>}
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="mt-4">
        {connection && (
          <ConnectionPanel
            // A fresh form whenever the saved settings change, so it never shows stale text.
            key={`${connection.id}:${connection.enforced}:${JSON.stringify(connection.unlockWhen ?? null)}`}
            connection={connection}
            fromTitle={titleOf(connection.fromSceneId)}
            toTitle={titleOf(connection.toSceneId)}
            busy={saving.busy}
            error={saving.error}
            onSave={(settings) => void saving.run(async () => {
              await api.updateConnection(plan.id, connection.id, settings)
              onChanged()
            })}
            onDelete={() => void saving.run(async () => {
              await api.disconnect(plan.id, connection.id)
              onSelect(null)
              onChanged()
            })}
          />
        )}

        {scene && (
          <Card className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h3 className="text-base font-semibold text-slate-900">{scene.title || t('common.untitled')}</h3>
              {plan.startSceneId === scene.id && <p className="text-sm text-teal-800">{t('plan.startScene')}</p>}
            </div>
            <div className="flex gap-2">
              {plan.startSceneId !== scene.id && (
                <Button disabled={action.busy} onClick={() => void action.run(async () => { await api.setStartScene(plan.id, scene.id); onChanged() })}>
                  {t('plan.setStart')}
                </Button>
              )}
              <Link to={`/plans/${plan.id}/scenes/${scene.id}`} className="rounded-md bg-teal-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-teal-800">
                {t('flow.openScene')}
              </Link>
            </div>
          </Card>
        )}
      </div>
    </div>
  )
}
