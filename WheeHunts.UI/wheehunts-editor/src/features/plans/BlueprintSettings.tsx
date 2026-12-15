import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { Blueprint, DetailsInput } from '../../api/types'
import { Button, Card, ErrorBanner, SectionTitle, Select, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'

/** Publish or hide a blueprint, and say what it suits and needs. Only the owner sees this. */
export function BlueprintSettings({ blueprint, onChanged }: { blueprint: Blueprint; onChanged: () => void }) {
  return (
    <div className="flex flex-col gap-8">
      <PublishSection blueprint={blueprint} onChanged={onChanged} />
      <DetailsSection blueprint={blueprint} onChanged={onChanged} />
    </div>
  )
}

function PublishSection({ blueprint, onChanged }: { blueprint: Blueprint; onChanged: () => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const isPublic = blueprint.isPublic === true

  const toggle = async () => {
    // Publishing shows everything to every author, so ask first. Hiding it again needs no question.
    if (!isPublic && !window.confirm(t('plan.publish.confirm'))) return
    const done = await action.run(() => api.setVisibility(blueprint.id, !isPublic))
    if (done) onChanged()
  }

  return (
    <section data-tour="share-publish" aria-label={t('plan.publish.title')}>
      <SectionTitle help={t('plan.publish.help')}>{t('plan.publish.title')}</SectionTitle>
      <Card className="flex flex-col gap-3">
        <p className="text-sm text-slate-700">{isPublic ? t('plan.public') : t('plan.publish.private')}</p>
        <div>
          <Button disabled={action.busy} onClick={() => void toggle()}>
            {isPublic ? t('plan.unpublish.button') : t('plan.publish.button')}
          </Button>
        </div>
        {action.error && <ErrorBanner error={action.error} />}
      </Card>
    </section>
  )
}

const asInput = (blueprint: Blueprint): DetailsInput => ({
  ageMin: blueprint.details?.ageMin ?? null,
  ageMax: blueprint.details?.ageMax ?? null,
  prepMinutes: blueprint.details?.prepMinutes ?? null,
  reusable: blueprint.details?.reusable ?? false,
  yields: blueprint.details?.yields ?? null,
  materials: (blueprint.details?.materials ?? []).map((m) => ({ id: m.id, quantity: m.quantity, optional: m.optional })),
})

const toNumber = (text: string): number | null => (text.trim() === '' ? null : Number(text))

function DetailsSection({ blueprint, onChanged }: { blueprint: Blueprint; onChanged: () => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const catalogue = useLoad(() => api.listMaterials(), 'materials')
  const [draft, setDraft] = useState<DetailsInput>(() => asInput(blueprint))
  const [saved, setSaved] = useState(false)
  const [pick, setPick] = useState('')
  const materials = catalogue.state === 'ready' ? catalogue.data : []
  const nameOf = (id: string) => materials.find((m) => m.id === id)?.name ?? id

  const change = (next: DetailsInput) => { setDraft(next); setSaved(false) }
  const setMaterial = (id: string, patch: Partial<DetailsInput['materials'][number]>) =>
    change({ ...draft, materials: draft.materials.map((m) => (m.id === id ? { ...m, ...patch } : m)) })

  const save = async () => {
    const done = await action.run(() => api.setDetails(blueprint.id, draft))
    if (done) { setSaved(true); onChanged() }
  }

  return (
    <section data-tour="share-details" aria-label={t('details.title')}>
      <SectionTitle help={t('details.help')}>{t('details.title')}</SectionTitle>
      <Card className="flex flex-col gap-4">
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <TextInput
            label={t('details.ageMin')} type="number" min={0} max={120}
            value={draft.ageMin ?? ''} onChange={(e) => change({ ...draft, ageMin: toNumber(e.target.value) })}
          />
          <TextInput
            label={t('details.ageMax')} type="number" min={0} max={120}
            value={draft.ageMax ?? ''} onChange={(e) => change({ ...draft, ageMax: toNumber(e.target.value) })}
          />
          <TextInput
            label={t('details.prepMinutes')} type="number" min={0}
            value={draft.prepMinutes ?? ''} onChange={(e) => change({ ...draft, prepMinutes: toNumber(e.target.value) })}
          />
        </div>
        <TextInput
          label={t('details.yields')} maxLength={200}
          value={draft.yields ?? ''} onChange={(e) => change({ ...draft, yields: e.target.value || null })}
        />
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={draft.reusable} onChange={(e) => change({ ...draft, reusable: e.target.checked })} />
          {t('details.reusable')}
        </label>

        <fieldset className="flex flex-col gap-2">
          <legend className="text-sm font-medium text-slate-700">{t('details.materials')}</legend>
          <ul className="flex flex-col gap-2">
            {draft.materials.map((m) => (
              <li key={m.id} className="flex flex-wrap items-center gap-3 text-sm">
                <span className="min-w-40 font-medium">{nameOf(m.id)}</span>
                <label className="flex items-center gap-1">
                  {t('details.material.quantity')}
                  <input
                    type="number" min={1} max={999} className="w-20 rounded border border-slate-300 px-2 py-1"
                    value={m.quantity} onChange={(e) => setMaterial(m.id, { quantity: Math.max(1, Number(e.target.value) || 1) })}
                  />
                </label>
                <label className="flex items-center gap-1">
                  <input type="checkbox" checked={m.optional} onChange={(e) => setMaterial(m.id, { optional: e.target.checked })} />
                  {t('details.material.optional')}
                </label>
                <Button
                  aria-label={t('details.material.remove', { name: nameOf(m.id) })}
                  onClick={() => change({ ...draft, materials: draft.materials.filter((x) => x.id !== m.id) })}
                >
                  ×
                </Button>
              </li>
            ))}
          </ul>
          <div className="flex items-end gap-2">
            <Select label={t('details.material.pick')} value={pick} onChange={(e) => setPick(e.target.value)}>
              <option value="">{t('merge.choose')}</option>
              {materials.filter((m) => !draft.materials.some((x) => x.id === m.id)).map((m) => (
                <option key={m.id} value={m.id}>{m.name}</option>
              ))}
            </Select>
            <Button
              disabled={pick === ''}
              onClick={() => { change({ ...draft, materials: [...draft.materials, { id: pick, quantity: 1, optional: false }] }); setPick('') }}
            >
              {t('details.material.add')}
            </Button>
          </div>
        </fieldset>

        <div className="flex items-center gap-3">
          <Button variant="primary" disabled={action.busy} onClick={() => void save()}>{t('details.save')}</Button>
          {saved && <span role="status" className="text-sm text-teal-700">{t('details.saved')}</span>}
        </div>
        {action.error && <ErrorBanner error={action.error} />}
      </Card>
    </section>
  )
}
