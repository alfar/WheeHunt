import { useId, useState } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import type { MediaReference, MediaSource } from '../../api/types'
import { Select, TextInput } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'
import { useUploadVisibility } from '../plans/PlanKindContext'

type Kind = MediaReference['kind']

const kindLabels: Record<Kind, MessageKey> = {
  asset: 'media.kind.asset',
  url: 'media.kind.url',
  sprite: 'media.kind.sprite',
  none: 'media.kind.empty',
}

/** What a freshly chosen kind starts as. An upload or address with nothing in it is not valid until filled in; `none` is. */
const blank = (kind: Kind): MediaReference => {
  switch (kind) {
    case 'asset': return { kind, mediaId: '' }
    case 'url': return { kind, url: '' }
    case 'none': return { kind }
    case 'sprite': return { kind, sheet: { kind: 'asset', mediaId: '' }, columns: 4, rows: 4, index: 0 }
  }
}

interface Props {
  label: string
  value: MediaReference | undefined
  onChange: (value: MediaReference | undefined) => void
  /** Offers "no image" as a choice. */
  optional?: boolean
  /**
   * Narrow the choices (a sprite sheet can only be an upload or an address). Defaults to every kind: "empty" (to do later)
   * is offered only where a picture is required, since a field that may be left out is never to do.
   */
  kinds?: Kind[]
}

/**
 * Picks a picture the way every block gives one: an upload, an address, one cell of a sprite sheet, or "empty", which
 * leaves it still to do (a hunt lists it, a blueprint does not mind). One field for all of them, so each block editor gets
 * them for free.
 */
export function MediaReferenceField({ label, value, onChange, optional = false, kinds }: Props) {
  const t = useT()
  kinds ??= optional ? ['asset', 'url', 'sprite'] : ['asset', 'url', 'sprite', 'none']
  return (
    <fieldset className="flex flex-col gap-2 rounded-md border border-slate-200 p-3">
      <legend className="px-1 text-sm font-medium text-slate-700">{label}</legend>
      <Select
        label={t('media.kind')}
        value={value?.kind ?? ''}
        onChange={(e) => onChange(e.target.value === '' ? undefined : blank(e.target.value as Kind))}
      >
        {optional && <option value="">{t('media.kind.none')}</option>}
        {kinds.map((k) => <option key={k} value={k}>{t(kindLabels[k])}</option>)}
      </Select>

      {value?.kind === 'asset' && <UploadPicker value={value} onChange={onChange} />}
      {value?.kind === 'url' && (
        <TextInput label={t('media.url')} value={value.url} placeholder="https://" onChange={(e) => onChange({ kind: 'url', url: e.target.value })} />
      )}
      {value?.kind === 'none' && <p className="text-sm text-slate-500">{t('media.empty.hint')}</p>}
      {value?.kind === 'sprite' && <SpritePicker value={value} onChange={onChange} />}
    </fieldset>
  )
}

/** Uploads an image (public in a blueprint, a private photo in a hunt) and shows what is there now. */
function UploadPicker({ value, onChange }: { value: MediaSource & { kind: 'asset' }; onChange: (v: MediaSource) => void }) {
  const api = useApi()
  const t = useT()
  const visibility = useUploadVisibility()
  const inputId = useId()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | Error | null>(null)

  const upload = async (file: File | undefined) => {
    if (!file) return
    setBusy(true)
    setError(null)
    try {
      const image = await api.uploadImage(file, visibility)
      onChange({ kind: 'asset', mediaId: image.id })
    } catch (e) {
      setError(e as Error)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="flex flex-col gap-2">
      {value.mediaId !== '' && <img src={api.mediaUrl(value.mediaId, 'thumb')} alt="" className="h-24 w-24 rounded border border-slate-200 object-cover" />}
      <label htmlFor={inputId} className="text-sm font-medium text-slate-700">{value.mediaId === '' ? t('media.upload') : t('media.replace')}</label>
      <input
        id={inputId}
        type="file"
        accept=".png,.jpg,.jpeg,.webp,.gif"
        disabled={busy}
        onChange={(e) => void upload(e.target.files?.[0])}
        className="text-sm"
      />
      {busy && <p role="status" className="text-sm text-slate-500">{t('media.uploading')}</p>}
      {error && <p role="alert" className="text-sm text-red-700">{error.message}</p>}
    </div>
  )
}

const sourceUrl = (source: MediaSource, mediaUrl: (id: string) => string) =>
  source.kind === 'asset' ? (source.mediaId === '' ? null : mediaUrl(source.mediaId)) : source.url === '' ? null : source.url

/** The sheet, how it is cut into cells, and a grid over the sheet to click the cell that is meant. */
function SpritePicker({ value, onChange }: { value: Extract<MediaReference, { kind: 'sprite' }>; onChange: (v: MediaReference) => void }) {
  const api = useApi()
  const t = useT()
  const url = sourceUrl(value.sheet, (id) => api.mediaUrl(id, 'display'))
  const cells = value.columns * value.rows

  const setGrid = (patch: { columns?: number; rows?: number }) => {
    const columns = Math.min(32, Math.max(1, patch.columns ?? value.columns))
    const rows = Math.min(32, Math.max(1, patch.rows ?? value.rows))
    onChange({ ...value, columns, rows, index: Math.min(value.index, columns * rows - 1) })
  }

  return (
    <div className="flex flex-col gap-2">
      <MediaReferenceField
        label={t('media.sheet')}
        kinds={['asset', 'url']}
        value={value.sheet}
        onChange={(sheet) => sheet && (sheet.kind === 'asset' || sheet.kind === 'url') && onChange({ ...value, sheet })}
      />
      <div className="grid grid-cols-2 gap-2">
        <TextInput label={t('media.columns')} type="number" min={1} max={32} value={value.columns} onChange={(e) => setGrid({ columns: Number(e.target.value) })} />
        <TextInput label={t('media.rows')} type="number" min={1} max={32} value={value.rows} onChange={(e) => setGrid({ rows: Number(e.target.value) })} />
      </div>
      {url && (
        <div>
          <p className="mb-1 text-sm font-medium text-slate-700">{t('media.cell')}</p>
          <div
            className="relative w-full max-w-xs border border-slate-300 bg-slate-100"
            style={{ backgroundImage: `url("${url}")`, backgroundSize: '100% 100%', aspectRatio: String(value.columns / value.rows) }}
          >
            <div className="absolute inset-0 grid" style={{ gridTemplateColumns: `repeat(${value.columns}, 1fr)`, gridTemplateRows: `repeat(${value.rows}, 1fr)` }}>
              {Array.from({ length: cells }, (_, i) => (
                <button
                  key={i}
                  type="button"
                  aria-label={t('media.cell.n', { n: i + 1 })}
                  aria-pressed={i === value.index}
                  onClick={() => onChange({ ...value, index: i })}
                  className={`border border-white/60 focus:outline-2 focus:outline-teal-600 ${i === value.index ? 'bg-teal-500/50 ring-2 ring-teal-700' : 'hover:bg-white/30'}`}
                />
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
