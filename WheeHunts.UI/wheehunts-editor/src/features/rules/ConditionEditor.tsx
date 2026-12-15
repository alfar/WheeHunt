import { XMarkIcon } from '@heroicons/react/24/outline'
import { useId, useState } from 'react'
import type { Condition } from '../../api/types'
import { Button, Field, Select, TextArea, TextInput } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'
import {
  conditionKinds, isComplete, newCondition, readCondition, writeCondition,
  type ConditionDraft, type ConditionKind, type ItemPlace, type SimpleCondition,
} from './conditions'
import { ItemPicker, PuzzlePicker, RolePicker, ScenePicker } from './pickers'
import type { PlanRefs } from './refs'

interface Props {
  label: string
  /** The condition as saved, or null for none. The editor keeps its own draft after it first shows. */
  value: Condition | null | undefined
  onChange: (condition: Condition | null) => void
  refs: PlanRefs
  /** Flag names the plan already uses, offered while typing one. */
  flags?: string[]
  disabled?: boolean
  /** The caller already shows the label as a heading, so it is only kept for screen readers. */
  hideLabel?: boolean
  /** With no condition yet, begin with one empty part instead of an empty list (the caller's "add a condition" was just pressed). */
  startWithPart?: boolean
}

const kindLabels: Record<ConditionKind, MessageKey> = {
  puzzleSolved: 'cond.kind.puzzleSolved',
  hasItem: 'cond.kind.hasItem',
  flag: 'cond.kind.flag',
  previousScene: 'cond.kind.previousScene',
  roleAt: 'cond.kind.roleAt',
  isRole: 'cond.kind.isRole',
}

/**
 * A condition from a list of parts, each picked from what the plan has: "this puzzle is solved", "carrying this item".
 * Several parts are joined with all or any. A condition the builder cannot show exactly (it is shown as JSON) is never
 * rewritten by it; the author can still change it there. Used for the unlock condition of a connection and for the
 * "only if" of a rule, so both mean the same thing.
 */
export function ConditionEditor({ label, value, onChange, refs, flags = [], disabled, hideLabel, startWithPart }: Props) {
  const t = useT()
  const [draft, setDraft] = useState<ConditionDraft | null>(() => {
    const read = readCondition(value)
    return startWithPart && read && read.parts.length === 0 ? { ...read, parts: [newCondition('puzzleSolved')] } : read
  })
  const [jsonMode, setJsonMode] = useState(() => draft === null)
  const [text, setText] = useState(() => (value ? JSON.stringify(value, null, 2) : ''))
  const [problem, setProblem] = useState<MessageKey | null>(null)

  const change = (next: ConditionDraft) => {
    setDraft(next)
    onChange(writeCondition(next))
  }

  const editJson = (next: string) => {
    setText(next)
    if (next.trim() === '') {
      setProblem(null)
      onChange(null)
      return
    }

    let parsed: unknown
    try {
      parsed = JSON.parse(next)
    } catch {
      setProblem('flow.condition.notJson')
      return
    }

    if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
      setProblem('flow.condition.notObject')
      return
    }

    setProblem(null)
    onChange(parsed as Condition)
  }

  const showBuilder = () => {
    let parsed: Condition | null = null
    if (text.trim() !== '') {
      try {
        parsed = JSON.parse(text) as Condition
      } catch {
        setProblem('flow.condition.notJson')
        return
      }
    }

    const read = readCondition(parsed)
    if (read === null) {
      setProblem('cond.tooSpecial')
      return
    }

    setProblem(null)
    setDraft(read)
    setJsonMode(false)
  }

  const showJson = () => {
    setText(draft ? JSON.stringify(writeCondition(draft), null, 2).replace(/^null$/, '') : text)
    setProblem(null)
    setJsonMode(true)
  }

  if (jsonMode || draft === null) {
    return (
      <div className="flex flex-col gap-2">
        <TextArea
          label={label}
          hint={t('cond.json.help')}
          rows={6}
          spellCheck={false}
          disabled={disabled}
          className="font-mono text-xs"
          value={text}
          onChange={(e) => editJson(e.target.value)}
        />
        {problem && <p role="alert" className="text-sm text-red-700">{t(problem)}</p>}
        <div><Button variant="ghost" disabled={disabled} onClick={showBuilder}>{t('cond.builder')}</Button></div>
      </div>
    )
  }

  const update = (index: number, part: SimpleCondition) => change({ ...draft, parts: draft.parts.map((p, i) => (i === index ? part : p)) })

  return (
    <fieldset className="flex flex-col gap-3" disabled={disabled}>
      <legend className={hideLabel ? 'sr-only' : 'mb-1 text-sm font-medium text-slate-700'}>{label}</legend>

      {draft.parts.length === 0 && <p className="text-sm text-slate-500">{t('cond.none')}</p>}

      {draft.parts.length > 1 && (
        <Select label={t('cond.join')} value={draft.join} onChange={(e) => change({ ...draft, join: e.target.value === 'any' ? 'any' : 'all' })}>
          <option value="all">{t('cond.join.all')}</option>
          <option value="any">{t('cond.join.any')}</option>
        </Select>
      )}

      {draft.parts.map((part, index) => (
        <div key={index} className="flex flex-col gap-2 rounded-md border border-slate-200 bg-slate-50 p-3">
          <div className="flex items-end gap-2">
            <div className="flex-1">
              <Select
                label={t('cond.kind')}
                value={part.kind}
                onChange={(e) => update(index, newCondition(e.target.value as ConditionKind))}
              >
                {conditionKinds.map((k) => <option key={k} value={k}>{t(kindLabels[k])}</option>)}
              </Select>
            </div>
            <Button variant="ghost" aria-label={t('cond.remove')} onClick={() => change({ ...draft, parts: draft.parts.filter((_, i) => i !== index) })}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
          </div>
          <PartFields part={part} refs={refs} flags={flags} onChange={(next) => update(index, next)} />
          {!isComplete(part) && <p className="text-xs text-amber-800">{t('cond.unfinished')}</p>}
        </div>
      ))}

      <div className="flex flex-wrap gap-2">
        <Button onClick={() => change({ ...draft, parts: [...draft.parts, newCondition('puzzleSolved')] })}>+ {t('cond.add')}</Button>
        <Button variant="ghost" onClick={showJson}>{t('cond.json')}</Button>
      </div>
    </fieldset>
  )
}

function PartFields({ part, refs, flags, onChange }: { part: SimpleCondition; refs: PlanRefs; flags: string[]; onChange: (part: SimpleCondition) => void }) {
  const t = useT()
  const listId = useId()
  switch (part.kind) {
    case 'puzzleSolved':
      return <PuzzlePicker value={part.puzzle} onChange={(puzzle) => onChange({ kind: 'puzzleSolved', puzzle })} refs={refs} />
    case 'hasItem':
      return (
        <div className="flex flex-col gap-2">
          <div className="grid gap-2 sm:grid-cols-[1fr_8rem]">
            <ItemPicker value={part.item} onChange={(item) => onChange({ ...part, item })} refs={refs} />
            <TextInput
              label={t('cond.count')}
              type="number"
              min={1}
              value={part.count}
              onChange={(e) => onChange({ ...part, count: Math.max(1, Math.floor(Number(e.target.value)) || 1) })}
            />
          </div>
          <Select
            label={t('cond.item.where')}
            value={part.at}
            onChange={(e) => {
              const at = e.target.value as ItemPlace
              onChange({ ...part, at, scene: at === 'scene' ? part.scene : undefined })
            }}
          >
            <option value="me">{t('cond.item.me')}</option>
            <option value="here">{t('cond.item.here')}</option>
            <option value="scene">{t('cond.item.scene')}</option>
          </Select>
          {part.at === 'scene' && (
            <ScenePicker label={t('cond.item.sceneLabel')} value={part.scene} onChange={(scene) => onChange({ ...part, scene })} refs={refs} />
          )}
        </div>
      )
    case 'flag':
      return (
        <div className="grid gap-2 sm:grid-cols-2">
          <Field label={t('cond.flag.name')} hint={t('cond.flag.help')}>
            {(id) => (
              <>
                <input
                  id={id}
                  list={listId}
                  className="w-full rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus:border-teal-600 focus:outline-2 focus:outline-teal-600"
                  value={part.name}
                  onChange={(e) => onChange({ ...part, name: e.target.value })}
                />
                <datalist id={listId}>{flags.map((f) => <option key={f} value={f} />)}</datalist>
              </>
            )}
          </Field>
          <Select label={t('cond.flag.state')} value={part.set ? 'set' : 'unset'} onChange={(e) => onChange({ ...part, set: e.target.value === 'set' })}>
            <option value="set">{t('cond.flag.set')}</option>
            <option value="unset">{t('cond.flag.unset')}</option>
          </Select>
        </div>
      )
    case 'previousScene':
      return <ScenePicker label={t('cond.previousScene')} value={part.scene} onChange={(scene) => onChange({ kind: 'previousScene', scene })} refs={refs} />
    case 'roleAt':
      return (
        <div className="flex flex-col gap-2">
          <RolePicker
            label={t('cond.roleAt.role')}
            value={part.role}
            onChange={(role) => onChange({ ...part, role })}
            refs={refs}
            anyLabel={t(part.current ? 'cond.roleAt.me' : 'cond.roleAt.other')}
          />
          <ScenePicker label={t('cond.roleAt.scene')} value={part.scene} onChange={(scene) => onChange({ ...part, scene })} refs={refs} anyLabel={t('cond.roleAt.here')} />
          <label className="flex items-start gap-2 text-sm text-slate-700">
            <input type="checkbox" className="mt-1 h-4 w-4" checked={part.current} onChange={(e) => onChange({ ...part, current: e.target.checked })} />
            <span>{t('cond.roleAt.current')}</span>
          </label>
        </div>
      )
    case 'isRole':
      return <RolePicker label={t('cond.isRole.role')} value={part.role} onChange={(role) => onChange({ kind: 'isRole', role })} refs={refs} />
  }
}
