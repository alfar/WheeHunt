import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Scene, SceneInput, SceneMedium } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, Select, TextArea, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { Link } from '../../router'

interface Props {
  /** Where the plan is edited (`/hunts/<id>` or `/blueprints/<id>`); the scene's own page hangs under it. */
  basePath: string
  scene: Pick<Scene, 'id' | 'title' | 'description' | 'medium' | 'place'>
  isStart: boolean
  busy?: boolean
  /** The server's answer to the last change, for example a title that is too long. */
  error?: ApiError | null
  onSave: (input: SceneInput) => void
  onMakeStart: () => void
  /** Makes a new scene with this title and connects this scene to it. */
  onAddAfter: (title: string) => void
  onDelete: () => void
}

const media: SceneMedium[] = ['Virtual', 'Physical', 'Hybrid']

/**
 * One scene, edited from the graph: its title, what kind it is, where it is and a note for the author. The content
 * the players see (the blocks) has its own page. From here a scene can also become the start, be deleted with its
 * connections, or get a next scene made and connected in one step.
 */
export function ScenePanel({ basePath, scene, isStart, busy, error, onSave, onMakeStart, onAddAfter, onDelete }: Props) {
  const t = useT()
  const [title, setTitle] = useState(scene.title)
  const [medium, setMedium] = useState<SceneMedium>(scene.medium)
  const [place, setPlace] = useState(scene.place ?? '')
  const [description, setDescription] = useState(scene.description ?? '')
  const [next, setNext] = useState('')

  const orNull = (value: string) => (value.trim() === '' ? null : value)
  const dirty = title !== scene.title || medium !== scene.medium || place !== (scene.place ?? '') || description !== (scene.description ?? '')

  return (
    <Card className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-base font-semibold text-slate-900">{scene.title || t('common.untitled')}</h3>
        {isStart && <span className="rounded bg-teal-100 px-2 py-0.5 text-xs text-teal-800">{t('plan.startScene')}</span>}
      </div>

      <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); onSave({ title, medium, place: orNull(place), description: orNull(description) }) }}>
        <div data-tour="panel-scene-form" className="flex flex-col gap-3">
          <TextInput label={t('scene.title')} value={title} onChange={(e) => setTitle(e.target.value)} />
          <Select label={t('scene.medium')} value={medium} onChange={(e) => setMedium(e.target.value as SceneMedium)}>
            {media.map((m) => <option key={m} value={m}>{t(`medium.${m}`)}</option>)}
          </Select>
          <TextInput label={t('scene.place')} value={place} onChange={(e) => setPlace(e.target.value)} />
          <TextArea label={t('scene.description')} rows={2} value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>
        {error && <ErrorBanner error={error} />}
        <div className="flex flex-wrap items-center gap-2">
          <Button type="submit" variant="primary" disabled={busy || !dirty || title.trim() === ''}>{t('common.save')}</Button>
          {!isStart && <Button type="button" data-tour="panel-scene-start" disabled={busy} onClick={onMakeStart}>{t('plan.setStart')}</Button>}
          <Link to={`${basePath}/scenes/${scene.id}`} data-tour="panel-scene-open" className="rounded-md bg-teal-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-teal-800">
            {t('flow.openScene')}
          </Link>
        </div>
      </form>

      <form
        data-tour="panel-scene-next"
        className="flex flex-col items-start gap-2 border-t border-slate-200 pt-4"
        onSubmit={(e) => { e.preventDefault(); if (next.trim() !== '') { onAddAfter(next.trim()); setNext('') } }}
      >
        <div className="w-full">
          <TextInput label={t('flow.addAfter')} hint={t('flow.addAfter.help')} value={next} onChange={(e) => setNext(e.target.value)} />
        </div>
        <Button type="submit" disabled={busy || next.trim() === ''}>{t('plan.addScene')}</Button>
      </form>

      <div data-tour="panel-scene-delete" className="border-t border-slate-200 pt-4">
        <ConfirmButton disabled={busy} onConfirm={onDelete}>{t('scene.delete')}</ConfirmButton>
      </div>
    </Card>
  )
}
