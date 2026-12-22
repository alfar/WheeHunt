import { XMarkIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import type { MediaReference } from '../../api/types'
import { Button, Field as FormField, Select, TextArea, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import type { Field } from './blockTypes'
import { MediaReferenceField } from './MediaReferenceField'

type Config = Record<string, unknown>
interface Pair { image: MediaReference; alt: string; target?: MediaReference }

interface Props {
  fields: Field[]
  config: Config
  onChange: (config: Config) => void
}

/**
 * The form of a block, generated from its list of fields. An optional field that is cleared leaves the config
 * (the server treats an absent value and an empty one differently), and so do the fields that only make sense
 * with it (the description of an image that is no longer there).
 */
export function ConfigForm({ fields, config, onChange }: Props) {
  const set = (name: string, value: unknown) => {
    const next: Config = { ...config }
    if (value === undefined) {
      delete next[name]
      for (const f of fields) if ('showWhen' in f && f.showWhen === name) delete next[f.name]
    } else {
      next[name] = value
    }
    // A field that is only shown for one value of another (the slice of a nine-slice) must not stay when that value goes.
    for (const f of fields) if (f.kind === 'sides' && f.showIf && (next[f.showIf.name] ?? defaultOf(fields, f.showIf.name)) !== f.showIf.equals) delete next[f.name]
    onChange(next)
  }

  return (
    <div className="flex flex-col gap-3">
      {fields.map((field) => {
        if ('showWhen' in field && field.showWhen && config[field.showWhen] === undefined) return null
        if (field.kind === 'sides' && field.showIf && (config[field.showIf.name] ?? defaultOf(fields, field.showIf.name)) !== field.showIf.equals) return null
        return <FieldInput key={field.name} field={field} value={config[field.name]} set={(v) => set(field.name, v)} />
      })}
    </div>
  )
}

function FieldInput({ field, value, set }: { field: Field; value: unknown; set: (value: unknown) => void }) {
  const t = useT()
  switch (field.kind) {
    case 'text': {
      const text = typeof value === 'string' ? value : ''
      const change = (v: string) => set(v === '' && !field.required ? undefined : v)
      return field.multiline
        ? <TextArea label={t(field.label)} rows={field.required ? 3 : 2} maxLength={field.maxLength} value={text} onChange={(e) => change(e.target.value)} />
        : <TextInput label={t(field.label)} maxLength={field.maxLength} value={text} onChange={(e) => change(e.target.value)} />
    }
    case 'number':
      return (
        <TextInput
          label={t(field.label)}
          type="number"
          min={field.min}
          max={field.max}
          value={typeof value === 'number' ? value : ''}
          onChange={(e) => set(e.target.value === '' ? undefined : Number(e.target.value))}
        />
      )
    case 'select':
      return (
        <Select label={t(field.label)} value={typeof value === 'string' ? value : field.defaultValue} onChange={(e) => set(e.target.value)}>
          {field.options.map((o) => <option key={o.value} value={o.value}>{t(o.label)}</option>)}
        </Select>
      )
    case 'media':
      return (
        <MediaReferenceField
          label={t(field.label)}
          optional={!field.required}
          kinds={field.wholeOnly ? (field.required ? ['asset', 'url', 'none'] : ['asset', 'url']) : undefined}
          value={value as MediaReference | undefined}
          onChange={set}
        />
      )
    case 'sides':
      return <SidesInput field={field} value={value as Partial<Record<Side, number>> | undefined} set={set} />
    case 'colour':
      return (
        <FormField label={t(field.label)}>
          {(id) => <input id={id} type="color" value={typeof value === 'string' ? value : '#000000'} onChange={(e) => set(e.target.value)} className="h-10 w-20" />}
        </FormField>
      )
    case 'checkbox':
      return (
        <label className="flex items-start gap-2 text-sm text-slate-700">
          <input type="checkbox" className="mt-0.5 h-4 w-4" checked={value === true} onChange={(e) => set(e.target.checked ? true : undefined)} />
          <span>
            {t(field.label)}
            {field.hint && <span className="block text-xs text-slate-500">{t(field.hint)}</span>}
          </span>
        </label>
      )
    case 'pairList': {
      const pairs = Array.isArray(value) ? (value as Pair[]) : []
      const change = (i: number, patch: Partial<Pair>) => set(pairs.map((p, j) => (j === i ? { ...p, ...patch } : p)))
      return (
        <fieldset className="flex flex-col gap-3">
          <legend className="text-sm font-medium text-slate-700">{t(field.label)}</legend>
          {pairs.map((pair, i) => (
            <div key={i} className="flex flex-col gap-2 rounded-md border border-slate-200 p-3">
              <div className="flex items-end gap-2">
                <div className="flex-1">
                  <TextInput label={t('block.drag.alt', { n: i + 1 })} maxLength={100} value={pair.alt ?? ''} onChange={(e) => change(i, { alt: e.target.value })} />
                </div>
                <Button variant="ghost" disabled={pairs.length <= field.min} aria-label={t('common.delete')} onClick={() => set(pairs.filter((_, j) => j !== i))}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
              </div>
              <MediaReferenceField label={t('block.drag.image')} value={pair.image} onChange={(image) => change(i, { image: image ?? { kind: 'none' } })} />
              <MediaReferenceField
                label={t('block.drag.target')}
                optional
                value={pair.target}
                onChange={(target) => set(pairs.map((p, j) => { if (j !== i) return p; const { target: _old, ...rest } = p; return target ? { ...rest, target } : rest }))}
              />
            </div>
          ))}
          <div>
            <Button disabled={pairs.length >= field.max} onClick={() => set([...pairs, { image: { kind: 'none' }, alt: '' }])}>+ {t('block.item.add')}</Button>
          </div>
        </fieldset>
      )
    }
    case 'intList':
      return <IntListInput label={t(field.label)} hint={t(field.hint)} value={Array.isArray(value) ? (value as number[]) : []} onChange={set} />
    case 'choiceList': {
      const items = Array.isArray(value) ? (value as string[]) : []
      return (
        <fieldset className="flex flex-col gap-2">
          <legend className="text-sm font-medium text-slate-700">{t(field.label)}</legend>
          {items.map((item, i) => (
            <div key={i} className="flex items-end gap-2">
              <div className="flex-1">
                <Select label={t('block.item.n', { n: i })} value={item} onChange={(e) => set(items.map((x, j) => (j === i ? e.target.value : x)))}>
                  {field.options.map((o) => <option key={o.value} value={o.value}>{t(o.label)}</option>)}
                </Select>
              </div>
              <Button variant="ghost" disabled={items.length <= field.min} aria-label={t('common.delete')} onClick={() => set(items.filter((_, j) => j !== i))}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
            </div>
          ))}
          <div>
            <Button disabled={items.length >= field.max} onClick={() => set([...items, field.options[0].value])}>+ {t('block.item.add')}</Button>
          </div>
        </fieldset>
      )
    }
  }
}

const sideNames = ['top', 'right', 'bottom', 'left'] as const
type Side = (typeof sideNames)[number]

/** What a select field shows while the config has no value for it. */
const defaultOf = (fields: Field[], name: string) => {
  const f = fields.find((x) => x.name === name)
  return f?.kind === 'select' ? f.defaultValue : undefined
}

/** Four pixel sizes in a row. Empty means "not set" (or 0 for a field that needs every side). */
function SidesInput({ field, value, set }: { field: Extract<Field, { kind: 'sides' }>; value: Partial<Record<Side, number>> | undefined; set: (value: unknown) => void }) {
  const t = useT()
  const change = (side: Side, text: string) => {
    const next: Partial<Record<Side, number>> = { ...value }
    if (text === '') delete next[side]
    else next[side] = Math.min(field.max, Math.max(0, Math.round(Number(text))))
    if (Object.keys(next).length === 0) return set(undefined)
    if (field.all) for (const s of sideNames) next[s] ??= 0
    set(next)
  }
  return (
    <fieldset className="flex flex-col gap-1">
      <legend className="text-sm font-medium text-slate-700">{t(field.label)}</legend>
      {field.hint && <p className="text-xs text-slate-500">{t(field.hint)}</p>}
      <div className="grid grid-cols-4 gap-2">
        {sideNames.map((side) => (
          <TextInput
            key={side}
            label={t(`block.side.${side}`)}
            type="number"
            min={0}
            max={field.max}
            value={value?.[side] ?? ''}
            onChange={(e) => change(side, e.target.value)}
          />
        ))}
      </div>
    </fieldset>
  )
}

/** "0, 2, 1": a list of whole numbers typed as text. It only reaches the config while it parses. */
function IntListInput({ label, hint, value, onChange }: { label: string; hint: string; value: number[]; onChange: (value: number[]) => void }) {
  const [text, setText] = useState(value.join(', '))
  const change = (next: string) => {
    setText(next)
    const parts = next.split(',').map((p) => p.trim()).filter((p) => p !== '')
    if (parts.every((p) => /^\d+$/.test(p))) onChange(parts.map(Number))
  }
  return <TextInput label={label} hint={hint} value={text} inputMode="numeric" onChange={(e) => change(e.target.value)} />
}
