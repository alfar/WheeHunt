import { XMarkIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import { Button, Select, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'

type Attributes = Record<string, unknown>
type Kind = 'text' | 'number' | 'yesno' | 'other'

/** One row being edited. Kept as text until it is valid, so half-typed rows (an empty key, "1.") are not lost. */
interface Row {
  key: string
  kind: Kind
  /** What is typed, for text and number; "true" or "false" for yes/no. */
  text: string
  /** The original value of a kind the editor cannot edit (an object or a list). */
  original?: unknown
}

const toRow = ([key, value]: [string, unknown]): Row => {
  if (typeof value === 'string') return { key, kind: 'text', text: value }
  if (typeof value === 'number') return { key, kind: 'number', text: String(value) }
  if (typeof value === 'boolean') return { key, kind: 'yesno', text: String(value) }
  return { key, kind: 'other', text: '', original: value }
}

const valueOf = (row: Row): { ok: true; value: unknown } | { ok: false } => {
  switch (row.kind) {
    case 'text': return { ok: true, value: row.text }
    case 'yesno': return { ok: true, value: row.text === 'true' }
    case 'other': return { ok: true, value: row.original }
    case 'number': {
      const n = Number(row.text)
      return row.text.trim() !== '' && Number.isFinite(n) ? { ok: true, value: n } : { ok: false }
    }
  }
}

/** The problem with each row, or null: an empty or repeated key, or a number that is not one. */
const problems = (rows: Row[]): (string | null)[] =>
  rows.map((row, i) => {
    if (row.key.trim() === '') return 'attribute.keyRequired'
    if (rows.findIndex((r) => r.key === row.key) !== i) return 'attribute.duplicate'
    if (!valueOf(row).ok) return 'attribute.notANumber'
    return null
  })

interface Props {
  value: Attributes | undefined
  /** Called with the attributes of the rows that are valid, or undefined when there are none. */
  onChange: (attributes: Attributes | undefined) => void
}

/**
 * A growable list of key/value pairs (the attributes rules can test on a role, such as role=thief or level=2). Each
 * row has a type because rules compare typed values: the text "2" is not the number 2. The component keeps its own
 * rows so a row that is not valid yet stays on screen, and it only reports the valid ones.
 */
export function AttributesField({ value, onChange }: Props) {
  const t = useT()
  const [rows, setRows] = useState<Row[]>(() => Object.entries(value ?? {}).map(toRow))
  const issues = problems(rows)

  const apply = (next: Row[]) => {
    setRows(next)
    const bad = problems(next)
    const valid = next.filter((_, i) => bad[i] === null)
    onChange(valid.length === 0 ? undefined : Object.fromEntries(valid.map((r) => [r.key, (valueOf(r) as { value: unknown }).value])))
  }
  const set = (index: number, patch: Partial<Row>) => apply(rows.map((r, i) => (i === index ? { ...r, ...patch } : r)))

  return (
    <fieldset className="flex flex-col gap-2 rounded-md border border-slate-200 p-3">
      <legend className="px-1 text-sm font-medium text-slate-700">{t('attributes.title')}</legend>
      {rows.length === 0 && <p className="text-sm text-slate-500">{t('attributes.none')}</p>}
      {rows.map((row, index) => (
        <div key={index} className="flex flex-col gap-1">
          <div className="flex items-end gap-2">
            <div className="flex-1">
              <TextInput label={t('attribute.key')} value={row.key} maxLength={64} onChange={(e) => set(index, { key: e.target.value })} />
            </div>
            {row.kind === 'other' ? (
              <p className="flex-1 pb-2 text-sm text-slate-500">{t('attribute.complex')}</p>
            ) : (
              <>
                <div className="w-28">
                  <Select
                    label={t('attribute.type')}
                    value={row.kind}
                    onChange={(e) => {
                      const kind = e.target.value as Kind
                      set(index, { kind, text: kind === 'yesno' ? 'true' : row.kind === 'yesno' ? '' : row.text })
                    }}
                  >
                    <option value="text">{t('attribute.type.text')}</option>
                    <option value="number">{t('attribute.type.number')}</option>
                    <option value="yesno">{t('attribute.type.yesno')}</option>
                  </Select>
                </div>
                <div className="flex-1">
                  {row.kind === 'yesno' ? (
                    <Select label={t('attribute.value')} value={row.text} onChange={(e) => set(index, { text: e.target.value })}>
                      <option value="true">{t('attribute.yes')}</option>
                      <option value="false">{t('attribute.no')}</option>
                    </Select>
                  ) : (
                    <TextInput
                      label={t('attribute.value')}
                      value={row.text}
                      inputMode={row.kind === 'number' ? 'decimal' : undefined}
                      onChange={(e) => set(index, { text: e.target.value })}
                    />
                  )}
                </div>
              </>
            )}
            <Button variant="ghost" onClick={() => apply(rows.filter((_, i) => i !== index))} aria-label={t('common.delete')}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
          </div>
          {issues[index] && <p role="status" className="text-sm text-amber-800">{t(issues[index] as 'attribute.duplicate')}</p>}
        </div>
      ))}
      <div>
        <Button onClick={() => apply([...rows, { key: '', kind: 'text', text: '' }])}>+ {t('attributes.add')}</Button>
      </div>
    </fieldset>
  )
}
