import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { Blueprint, BlueprintInput, CharacterDefinition, ItemDefinition } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, Loading, SaveBar, SectionTitle, TextArea, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useAutosave } from '../../hooks/useAutosave'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { CharactersEditor } from './CharactersEditor'
import { ItemsEditor } from './ItemsEditor'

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
  // The items editor offers the roles as they are being edited, not as last loaded.
  const [roles, setRoles] = useState(plan.characters)

  return (
    <div className="flex flex-col gap-8">
      <PlanDetails plan={plan} />
      <SceneList plan={plan} onChanged={onChanged} />
      <CharactersSection plan={plan} onDraft={setRoles} />
      <ItemsSection plan={plan} roles={roles} />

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

function CharactersSection({ plan, onDraft }: { plan: Blueprint; onDraft: (characters: CharacterDefinition[]) => void }) {
  const api = useApi()
  const t = useT()
  const { value, update, status, error, saveNow } = useAutosave<CharacterDefinition[]>(plan.characters, async (characters) => {
    await api.setCharacters(plan.id, characters)
  })
  return (
    <div>
      <SectionTitle action={<SaveBar status={status} onSave={() => void saveNow()} />}>{t('plan.characters')}</SectionTitle>
      <p className="mb-3 text-sm text-slate-500">{t('plan.characters.help')}</p>
      <CharactersEditor characters={value} onChange={(next) => { update(next); onDraft(next) }} scenes={plan.scenes} error={error} />
    </div>
  )
}

function ItemsSection({ plan, roles }: { plan: Blueprint; roles: CharacterDefinition[] }) {
  const api = useApi()
  const t = useT()
  const { value, update, status, error, saveNow } = useAutosave<ItemDefinition[]>(plan.items, async (items) => {
    await api.setItems(plan.id, items)
  })
  return (
    <div>
      <SectionTitle action={<SaveBar status={status} onSave={() => void saveNow()} />}>{t('plan.items')}</SectionTitle>
      <p className="mb-3 text-sm text-slate-500">{t('plan.items.help')}</p>
      <ItemsEditor items={value} onChange={update} scenes={plan.scenes} characters={roles} error={error} />
    </div>
  )
}

function SceneList({ plan, onChanged }: { plan: Blueprint; onChanged: () => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [title, setTitle] = useState('')

  const add = async () => {
    const scene = await action.run(() => api.addScene(plan.id, { title, description: null, medium: 'Virtual', place: null }))
    if (scene) {
      setTitle('')
      navigate(`/plans/${plan.id}/scenes/${scene.id}`)
    }
  }

  return (
    <div>
      <SectionTitle>{t('plan.scenes')}</SectionTitle>
      {plan.scenes.length === 0 && <p className="mb-3 text-sm text-slate-500">{t('plan.noScenes')}</p>}

      <ol className="mb-4 flex flex-col gap-2">
        {plan.scenes.map((scene, index) => (
          <li key={scene.id} className="flex items-center justify-between gap-3 rounded-lg border border-slate-200 bg-white p-3">
            <Link to={`/plans/${plan.id}/scenes/${scene.id}`} className="flex flex-1 items-center gap-3 hover:text-teal-700">
              <span className="w-6 text-right text-sm text-slate-400">{index + 1}</span>
              <span className="font-medium">{scene.title || t('common.untitled')}</span>
              <span className="rounded bg-slate-100 px-2 py-0.5 text-xs text-slate-600">{scene.medium}</span>
              {plan.startSceneId === scene.id && <span className="rounded bg-teal-100 px-2 py-0.5 text-xs text-teal-800">{t('plan.startScene')}</span>}
            </Link>
            {plan.startSceneId !== scene.id && (
              <Button variant="ghost" disabled={action.busy} onClick={() => void action.run(async () => { await api.setStartScene(plan.id, scene.id); onChanged() })}>
                {t('plan.setStart')}
              </Button>
            )}
          </li>
        ))}
      </ol>

      <form className="flex items-end gap-3" onSubmit={(e) => { e.preventDefault(); void add() }}>
        <div className="flex-1">
          <TextInput label={t('plan.newSceneTitle')} value={title} onChange={(e) => setTitle(e.target.value)} />
        </div>
        <Button type="submit" variant="primary" disabled={action.busy || title.trim() === ''}>{t('plan.addScene')}</Button>
      </form>
      {action.error && <div className="mt-3"><ErrorBanner error={action.error} /></div>}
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
