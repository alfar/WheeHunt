import { useState } from 'react'
import { Select } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import type { PlanRefs, PuzzleRef } from './refs'

/**
 * Pickers for the things a rule or a lock points at. They store the id the server needs, but the author only ever
 * sees names, so nobody has to dig a block id out of a scene. A value that points at something that is gone stays
 * on screen, marked, so it can be seen and changed instead of silently dropping.
 */

interface RefSelectProps {
  label: string
  value: string | undefined
  onChange: (value: string | undefined) => void
  options: { id: string; name: string }[]
  /** The text of the empty choice: "any scene". Without it the empty choice is "Choose...". */
  anyLabel?: string
}

function RefSelect({ label, value, onChange, options, anyLabel }: RefSelectProps) {
  const t = useT()
  const missing = value !== undefined && !options.some((o) => o.id === value)
  return (
    <Select label={label} value={value ?? ''} onChange={(e) => onChange(e.target.value === '' ? undefined : e.target.value)}>
      <option value="">{anyLabel ?? t('pick.choose')}</option>
      {missing && <option value={value}>{t('pick.missing', { id: value })}</option>}
      {options.map((o) => <option key={o.id} value={o.id}>{o.name || t('common.untitled')}</option>)}
    </Select>
  )
}

interface PickerProps {
  label?: string
  value: string | undefined
  onChange: (value: string | undefined) => void
  refs: PlanRefs
  anyLabel?: string
}

export function ScenePicker({ label, value, onChange, refs, anyLabel }: PickerProps) {
  const t = useT()
  return <RefSelect label={label ?? t('pick.scene')} value={value} onChange={onChange} options={refs.scenes.map((s) => ({ id: s.id, name: s.title }))} anyLabel={anyLabel} />
}

export function ItemPicker({ label, value, onChange, refs, anyLabel }: PickerProps) {
  const t = useT()
  return <RefSelect label={label ?? t('pick.item')} value={value} onChange={onChange} options={refs.items.map((i) => ({ id: i.id, name: i.name || i.id }))} anyLabel={anyLabel} />
}

export function RolePicker({ label, value, onChange, refs, anyLabel }: PickerProps) {
  const t = useT()
  return <RefSelect label={label ?? t('pick.role')} value={value} onChange={onChange} options={refs.roles.map((r) => ({ id: r.id, name: r.name || r.id }))} anyLabel={anyLabel} />
}

interface PuzzlePickerProps extends PickerProps {
  /** Only these puzzles can be chosen (for example only code words). */
  only?: (puzzle: PuzzleRef) => boolean
}

/**
 * Chooses a puzzle by going into a scene and picking one of the puzzle blocks in it. Two steps because a plan can have
 * many puzzles and the scene is what an author remembers.
 */
export function PuzzlePicker({ label, value, onChange, refs, anyLabel, only }: PuzzlePickerProps) {
  const t = useT()
  const allowed = refs.puzzles.filter((p) => !only || only(p))
  const current = refs.puzzles.find((p) => p.id === value)
  const [chosenScene, setChosenScene] = useState(current?.sceneId ?? '')
  const sceneId = current?.sceneId ?? chosenScene
  const scenes = refs.scenes.filter((s) => allowed.some((p) => p.sceneId === s.id))
  const inScene = allowed.filter((p) => p.sceneId === sceneId)
  const missing = value !== undefined && current === undefined

  const chooseScene = (id: string) => {
    setChosenScene(id)
    const there = allowed.filter((p) => p.sceneId === id)
    // A scene with a single puzzle needs no second choice.
    onChange(there.length === 1 ? there[0].id : undefined)
  }

  if (allowed.length === 0 && !missing) {
    return (
      <fieldset className="flex flex-col gap-1">
        <legend className="text-sm font-medium text-slate-700">{label ?? t('pick.puzzle')}</legend>
        <p className="text-sm text-slate-500">{t('pick.noPuzzles')}</p>
      </fieldset>
    )
  }

  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-1 text-sm font-medium text-slate-700">{label ?? t('pick.puzzle')}</legend>
      <div className="grid gap-2 sm:grid-cols-2">
        <Select label={t('pick.scene')} value={sceneId} onChange={(e) => chooseScene(e.target.value)}>
          <option value="">{t('pick.choose')}</option>
          {scenes.map((s) => <option key={s.id} value={s.id}>{s.title || t('common.untitled')}</option>)}
        </Select>
        <Select
          label={t('pick.puzzle')}
          value={value ?? ''}
          disabled={sceneId === '' && !missing}
          onChange={(e) => onChange(e.target.value === '' ? undefined : e.target.value)}
        >
          <option value="">{anyLabel ?? t('pick.choose')}</option>
          {missing && <option value={value}>{t('pick.missing', { id: value })}</option>}
          {inScene.map((p) => (
            <option key={p.id} value={p.id}>{[t(p.typeLabel), p.hint].filter(Boolean).join(': ')}</option>
          ))}
        </Select>
      </div>
      {value !== undefined && <p className="font-mono text-xs text-slate-500">{t('pick.puzzleId', { id: value })}</p>}
    </fieldset>
  )
}
