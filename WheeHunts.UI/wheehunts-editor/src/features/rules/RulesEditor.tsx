import { XMarkIcon } from '@heroicons/react/24/outline'
import { useId, useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { Interaction, RuleSet } from '../../api/types'
import { Button, Card, ErrorBanner, Field, Select, TextArea, TextInput } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'
import { ConditionEditor } from './ConditionEditor'
import { ItemPicker, PuzzlePicker, ScenePicker } from './pickers'
import type { PlanRefs } from './refs'
import {
  effectKind, effectKinds, isSimple, isTriggerKind, newEffect, newInteraction, newTrigger, triggerKinds, triggerName,
  type EffectKind, type TriggerKind,
} from './rules'

type Obj = Record<string, unknown>

interface Props {
  rules: RuleSet
  onChange: (rules: RuleSet) => void
  refs: PlanRefs
  /** Flag names the plan already uses, offered while typing one. */
  flags?: string[]
  /** The server's answer to the last save. When its path points into a rule (`$.interactions[1]...`), it shows on that rule. */
  error?: ApiError | null
}

const triggerLabels: Record<TriggerKind, MessageKey> = {
  sceneOpened: 'rules.trigger.sceneOpened',
  puzzleSolved: 'rules.trigger.puzzleSolved',
  codeEntered: 'rules.trigger.codeEntered',
  itemUsed: 'rules.trigger.itemUsed',
}

const effectLabels: Record<EffectKind, MessageKey> = {
  revealText: 'rules.effect.revealText',
  revealLetter: 'rules.effect.revealLetter',
  grantItem: 'rules.effect.grantItem',
  createItem: 'rules.effect.createItem',
  consumeItem: 'rules.effect.consumeItem',
  moveCharacter: 'rules.effect.moveCharacter',
  setFlag: 'rules.effect.setFlag',
}

const ruleIndexOf = (error: ApiError | null | undefined) => {
  const match = error?.path?.match(/^\$\.interactions\[(\d+)\]/)
  return match ? Number(match[1]) : null
}

/**
 * Edits the rules of a plan. The simple view lists each rule as "when this happens, and only if this holds, do this",
 * with pickers for scenes, puzzles and items. A rule it cannot show exactly stays as it is and is edited in the
 * advanced view, which is the whole rule set as JSON with the server's errors by path.
 */
export function RulesEditor({ rules, onChange, refs, flags = [], error }: Props) {
  const t = useT()
  const [advanced, setAdvanced] = useState(false)
  const [text, setText] = useState('')
  const [problem, setProblem] = useState<MessageKey | null>(null)
  const interactions = rules.interactions ?? []
  const errorIndex = ruleIndexOf(error)

  const setInteractions = (next: Interaction[]) => onChange({ ...rules, interactions: next })

  const toAdvanced = () => {
    setText(JSON.stringify(rules, null, 2))
    setProblem(null)
    setAdvanced(true)
  }

  const toSimple = () => {
    try {
      const parsed: unknown = JSON.parse(text)
      if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('not an object')
    } catch {
      setProblem('rules.json.invalid')
      return
    }

    setProblem(null)
    setAdvanced(false)
  }

  const editJson = (next: string) => {
    setText(next)
    try {
      const parsed: unknown = JSON.parse(next)
      if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
        setProblem('flow.condition.notObject')
        return
      }

      setProblem(null)
      onChange(parsed as RuleSet)
    } catch {
      setProblem('flow.condition.notJson')
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <div role="group" aria-label={t('rules.mode')} data-tour="panel-rules-mode" className="flex gap-2">
        <Button variant={advanced ? 'secondary' : 'primary'} aria-pressed={!advanced} onClick={toSimple}>{t('rules.simple')}</Button>
        <Button variant={advanced ? 'primary' : 'secondary'} aria-pressed={advanced} onClick={toAdvanced}>{t('rules.advanced')}</Button>
      </div>

      {advanced ? (
        <div className="flex flex-col gap-2">
          <TextArea
            label={t('rules.json.label')}
            hint={t('rules.json.help')}
            rows={20}
            spellCheck={false}
            className="font-mono text-xs"
            value={text}
            onChange={(e) => editJson(e.target.value)}
          />
          {problem && <p role="alert" className="text-sm text-red-700">{t(problem)}</p>}
          {error && <ErrorBanner error={error} />}
        </div>
      ) : (
        <>
          {interactions.length === 0 && <p className="text-sm text-slate-500">{t('rules.empty')}</p>}

          {interactions.map((interaction, index) => (
            <Card key={interaction.id} data-tour={index === 0 ? 'panel-rules-rule' : undefined} className="flex flex-col gap-4">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-base font-semibold text-slate-900">{t('rules.rule', { n: index + 1 })}</h3>
                <Button variant="ghost" aria-label={t('rules.delete')} onClick={() => setInteractions(interactions.filter((_, i) => i !== index))}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
              </div>

              {isSimple(interaction)
                ? (
                  <SimpleRule
                    interaction={interaction}
                    refs={refs}
                    flags={flags}
                    onChange={(next) => setInteractions(interactions.map((x, i) => (i === index ? next : x)))}
                  />
                )
                : <p className="rounded bg-slate-50 p-3 text-sm text-slate-600">{t('rules.advancedOnly', { trigger: triggerName(interaction) })}</p>}

              {errorIndex === index && error && <ErrorBanner error={error} />}
            </Card>
          ))}

          <div><Button data-tour="panel-rules-add" onClick={() => setInteractions([...interactions, newInteraction()])}>+ {t('rules.add')}</Button></div>
          {error && errorIndex === null && <ErrorBanner error={error} />}
        </>
      )}
    </div>
  )
}

function SimpleRule({ interaction, refs, flags, onChange }: { interaction: Interaction; refs: PlanRefs; flags: string[]; onChange: (next: Interaction) => void }) {
  const t = useT()
  const set = (patch: Partial<Interaction>) => onChange({ ...interaction, ...patch })
  const setWhen = (when: Interaction['when'] | null) => {
    const { when: _old, ...rest } = interaction
    onChange(when ? { ...rest, when } : rest)
  }

  const kind = interaction.on.type as TriggerKind
  const setEffect = (index: number, effect: Obj) => set({ effects: interaction.effects.map((e, i) => (i === index ? effect : e)) })

  return (
    <>
      <section className="flex flex-col gap-3">
        <Select
          label={t('rules.when')}
          value={kind}
          onChange={(e) => { if (isTriggerKind(e.target.value)) set({ on: newTrigger(e.target.value) }) }}
        >
          {triggerKinds.map((k) => <option key={k} value={k}>{t(triggerLabels[k])}</option>)}
        </Select>
        <TriggerFields on={interaction.on} refs={refs} onChange={(on) => set({ on })} />
      </section>

      <ConditionEditor
        label={t('rules.onlyIf')}
        value={interaction.when}
        onChange={setWhen}
        refs={refs}
        flags={flags}
      />

      <section className="flex flex-col gap-3">
        <h4 className="text-sm font-medium text-slate-700">{t('rules.then')}</h4>
        {interaction.effects.length === 0 && <p className="text-sm text-slate-500">{t('rules.effects.empty')}</p>}
        {interaction.effects.map((effect, index) => (
          <div key={index} className="flex flex-col gap-2 rounded-md border border-slate-200 bg-slate-50 p-3">
            <div className="flex items-end gap-2">
              <div className="flex-1">
                <Select
                  label={t('rules.effect.kind')}
                  value={effectKind(effect) ?? ''}
                  onChange={(e) => setEffect(index, newEffect(e.target.value as EffectKind))}
                >
                  {effectKinds.map((k) => <option key={k} value={k}>{t(effectLabels[k])}</option>)}
                </Select>
              </div>
              <Button variant="ghost" aria-label={t('rules.effect.remove')} onClick={() => set({ effects: interaction.effects.filter((_, i) => i !== index) })}><XMarkIcon className="size-4" aria-hidden="true" /></Button>
            </div>
            <EffectFields effect={effect} refs={refs} flags={flags} onChange={(next) => setEffect(index, next)} />
          </div>
        ))}
        <div><Button onClick={() => set({ effects: [...interaction.effects, newEffect('revealText')] })}>+ {t('rules.effect.add')}</Button></div>
      </section>
    </>
  )
}

function TriggerFields({ on, refs, onChange }: { on: Obj; refs: PlanRefs; onChange: (on: Obj) => void }) {
  const t = useT()
  const target = (on.on ?? {}) as Obj
  const [targetKind, setTargetKind] = useState<'any' | 'puzzle' | 'scene'>(
    typeof target.puzzle === 'string' ? 'puzzle' : typeof target.scene === 'string' ? 'scene' : 'any',
  )
  /** The trigger without one property, or with it when there is a value. */
  const with_ = (name: string, value: string | undefined) => {
    const { [name]: _old, ...rest } = on
    return value === undefined || value === '' ? rest : { ...rest, [name]: value }
  }

  switch (on.type) {
    case 'sceneOpened':
      return <ScenePicker value={on.scene as string | undefined} onChange={(scene) => onChange(with_('scene', scene))} refs={refs} anyLabel={t('rules.any.scene')} />
    case 'puzzleSolved':
      return <PuzzlePicker value={on.puzzle as string | undefined} onChange={(puzzle) => onChange(with_('puzzle', puzzle))} refs={refs} anyLabel={t('rules.any.puzzle')} />
    case 'codeEntered':
      return (
        <div className="flex flex-col gap-3">
          <PuzzlePicker
            value={on.puzzle as string | undefined}
            onChange={(puzzle) => onChange(with_('puzzle', puzzle))}
            refs={refs}
            only={(p) => p.type === 'code-word'}
            anyLabel={t('rules.any.codeWord')}
          />
          <TextInput
            label={t('rules.code')}
            hint={t('rules.code.help')}
            value={(on.code as string | undefined) ?? ''}
            onChange={(e) => onChange(with_('code', e.target.value))}
          />
        </div>
      )
    case 'itemUsed':
      return (
        <div className="flex flex-col gap-3">
          <ItemPicker value={(on.item as string) || undefined} onChange={(item) => onChange({ ...on, item: item ?? '' })} refs={refs} />
          <Select
            label={t('rules.item.target')}
            value={targetKind}
            onChange={(e) => {
              setTargetKind(e.target.value as 'any' | 'puzzle' | 'scene')
              onChange(with_('on', undefined))
            }}
          >
            <option value="any">{t('rules.target.any')}</option>
            <option value="puzzle">{t('rules.target.puzzle')}</option>
            <option value="scene">{t('rules.target.scene')}</option>
          </Select>
          {targetKind === 'puzzle' && (
            <PuzzlePicker value={target.puzzle as string | undefined} onChange={(puzzle) => onChange(puzzle ? { ...on, on: { puzzle } } : with_('on', undefined))} refs={refs} />
          )}
          {targetKind === 'scene' && (
            <ScenePicker value={target.scene as string | undefined} onChange={(scene) => onChange(scene ? { ...on, on: { scene } } : with_('on', undefined))} refs={refs} />
          )}
        </div>
      )
    default:
      return null
  }
}

function EffectFields({ effect, refs, flags, onChange }: { effect: Obj; refs: PlanRefs; flags: string[]; onChange: (effect: Obj) => void }) {
  const t = useT()
  const listId = useId()
  const kind = effectKind(effect)

  const count = (
    <TextInput
      label={t('cond.count')}
      type="number"
      min={1}
      value={typeof effect.count === 'number' ? effect.count : 1}
      onChange={(e) => {
        const n = Math.max(1, Math.floor(Number(e.target.value)) || 1)
        const { count: _old, ...rest } = effect
        onChange(n > 1 ? { ...rest, count: n } : rest)
      }}
    />
  )

  switch (kind) {
    case 'revealText':
      return <TextArea label={t('rules.message')} rows={2} maxLength={2000} value={(effect.content as string) ?? ''} onChange={(e) => onChange({ ...effect, content: e.target.value })} />
    case 'revealLetter':
      return <TextInput label={t('rules.letter')} maxLength={20} value={(effect.content as string) ?? ''} onChange={(e) => onChange({ ...effect, content: e.target.value })} />
    case 'grantItem':
    case 'createItem':
    case 'consumeItem':
      return (
        <div className="grid gap-2 sm:grid-cols-[1fr_8rem]">
          <ItemPicker value={(effect.item as string) || undefined} onChange={(item) => onChange({ ...effect, item: item ?? '' })} refs={refs} />
          {count}
        </div>
      )
    case 'moveCharacter':
      return <ScenePicker value={(effect.scene as string) || undefined} onChange={(scene) => onChange({ ...effect, scene: scene ?? '' })} refs={refs} />
    case 'setFlag': {
      const ref = effect.ref as Obj
      return (
        <Field label={t('cond.flag.name')} hint={t('cond.flag.help')}>
          {(id) => (
            <>
              <input
                id={id}
                list={listId}
                className="w-full rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus:border-teal-600 focus:outline-2 focus:outline-teal-600"
                value={(ref.name as string) ?? ''}
                onChange={(e) => onChange({ ...effect, ref: { ...ref, name: e.target.value } })}
              />
              <datalist id={listId}>{flags.map((f) => <option key={f} value={f} />)}</datalist>
            </>
          )}
        </Field>
      )
    }
    default:
      return null
  }
}
