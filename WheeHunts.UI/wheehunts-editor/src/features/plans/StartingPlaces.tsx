import { XMarkIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import type { ItemPlacement } from '../../api/types'
import { Button, Select, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'

/** The implicit team that a plan without roles plays (the server's `PlayContent.ImplicitCharacterId`). */
export const implicitTeamId = 'team'

interface Props {
  places: ItemPlacement[]
  onChange: (places: ItemPlacement[]) => void
  scenes: { id: string; title: string }[]
  /** The roles of the plan. With none, the only holder besides the scenes is the implicit team. */
  characters: { id: string; name: string }[]
}

/**
 * A whole number from 1 to 99. It keeps what is typed, so the field can be emptied before a new number goes in, and
 * only reports numbers that are valid. When it loses focus it shows the number that is actually kept.
 */
function CountInput({ label, value, onChange }: { label: string; value: number; onChange: (count: number) => void }) {
  const [text, setText] = useState(String(value))
  return (
    <TextInput
      label={label}
      type="number"
      min={1}
      max={99}
      value={text}
      onChange={(e) => {
        setText(e.target.value)
        const n = Number(e.target.value)
        if (Number.isInteger(n) && n >= 1 && n <= 99) onChange(n)
      }}
      onBlur={() => setText(String(value))}
    />
  )
}

const keyOf = (p: ItemPlacement) => (p.scene !== undefined ? `scene:${p.scene}` : `character:${p.character}`)
const fromKey = (key: string, count: number): ItemPlacement =>
  key.startsWith('scene:') ? { scene: key.slice(6), count } : { character: key.slice(10), count }

/**
 * Where an item lies when a game starts: on the floor of a scene, or in the inventory of a role (or of the team
 * when the plan has no roles). One row per place, each with a count. A place can be listed once per item.
 */
export function StartingPlaces({ places, onChange, scenes, characters }: Props) {
  const t = useT()
  const holders = [
    ...scenes.map((s) => ({ key: `scene:${s.id}`, label: t('item.start.floor', { scene: s.title || t('common.untitled') }) })),
    ...(characters.length > 0 ? characters : [{ id: implicitTeamId, name: t('item.start.team') }])
      .map((c) => ({ key: `character:${c.id}`, label: t('item.start.carries', { role: c.name || c.id }) })),
  ]
  const used = new Set(places.map(keyOf))
  const free = holders.filter((h) => !used.has(h.key))

  const replace = (index: number, next: ItemPlacement) => onChange(places.map((p, i) => (i === index ? next : p)))

  return (
    <fieldset className="flex flex-col gap-2 rounded-md border border-slate-200 p-3">
      <legend className="px-1 text-sm font-medium text-slate-700">{t('item.start')}</legend>
      {places.length === 0 && <p className="text-sm text-slate-500">{t('item.start.none')}</p>}
      {places.map((place, index) => (
        <div key={index} className="flex items-end gap-2">
          <div className="flex-1">
            <Select label={t('item.start.where')} value={keyOf(place)} onChange={(e) => replace(index, fromKey(e.target.value, place.count))}>
              {/* A place that is no longer in the plan stays selectable so it can be seen and removed. */}
              {!holders.some((h) => h.key === keyOf(place)) && <option value={keyOf(place)}>{t('item.start.unknown')}</option>}
              {holders.filter((h) => h.key === keyOf(place) || !used.has(h.key)).map((h) => <option key={h.key} value={h.key}>{h.label}</option>)}
            </Select>
          </div>
          <div className="w-24">
            <CountInput label={t('item.start.count')} value={place.count} onChange={(count) => replace(index, { ...place, count })} />
          </div>
          <Button variant="ghost" onClick={() => onChange(places.filter((_, i) => i !== index))} aria-label={t('common.delete')}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
        </div>
      ))}
      <div>
        <Button disabled={free.length === 0} onClick={() => onChange([...places, fromKey(free[0].key, 1)])}>+ {t('item.start.add')}</Button>
      </div>
    </fieldset>
  )
}
