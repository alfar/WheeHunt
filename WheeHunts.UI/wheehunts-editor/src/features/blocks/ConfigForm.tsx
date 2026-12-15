import { XMarkIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import type { MediaReference } from '../../api/types'
import { Button, Field as FormField, Select, TextArea, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import type { Field } from './blockTypes'
import { MediaReferenceField } from './MediaReferenceField'

type Config = Record<string, unknown>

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
    onChange(next)
  }

  return (
    <div className="flex flex-col gap-3">
      {fields.map((field) => {
        if ('showWhen' in field && field.showWhen && config[field.showWhen] === undefined) return null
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
      return <MediaReferenceField label={t(field.label)} optional={!field.required} value={value as MediaReference | undefined} onChange={set} />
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
