import type { ApiError } from '../../api/ApiError'
import type { HuntSlot } from '../../api/types'
import { Button, Card, ErrorBanner } from '../../components/ui'
import { useT } from '../../i18n/I18n'

interface Props {
  slots: HuntSlot[]
  /** Where the signed-in parent's browser can show one of their private photos. */
  photoUrl: (mediaId: string) => string
  /** The slot being saved, so its row can say so. */
  busySlot?: string | null
  error?: ApiError | null
  onUpload: (slot: string, file: File) => void
  onClear: (slot: string) => void
}

/**
 * One row per picture slot of the plan, where this hunt gets its own photo: the real screwdriver, the real toolbox.
 * The photo is private to the parent; players only see it inside the game, through a short-lived address. A slot
 * without a photo shows nothing to the players.
 */
export function HuntSlots({ slots, photoUrl, busySlot, error, onUpload, onClear }: Props) {
  const t = useT()
  if (slots.length === 0) return <p className="text-sm text-slate-500">{t('slot.none')}</p>

  return (
    <div className="flex flex-col gap-3">
      {error && <ErrorBanner error={error} />}
      <ul className="flex flex-col gap-3">
        {slots.map((s) => (
          <li key={s.slot}>
            <Card className="flex flex-wrap items-center gap-4">
              <div className="flex h-20 w-28 shrink-0 items-center justify-center overflow-hidden rounded-md bg-slate-100 text-xs text-slate-500">
                {s.mediaId
                  ? <img src={photoUrl(s.mediaId)} alt={t('slot.photo', { slot: s.slot })} className="h-full w-full object-cover" />
                  : t('slot.missing')}
              </div>
              <div className="min-w-0 flex-1">
                <p className="font-mono text-sm font-semibold text-slate-800">{s.slot}</p>
                <p className="text-sm text-slate-500">{busySlot === s.slot ? t('slot.saving') : s.mediaId ? t('slot.private') : t('slot.missing.help')}</p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {/* "capture" opens the camera on a phone, which is how a parent photographs the real thing. */}
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  capture="environment"
                  aria-label={t('slot.upload', { slot: s.slot })}
                  disabled={busySlot !== null && busySlot !== undefined}
                  className="max-w-56 text-sm file:mr-2 file:rounded-md file:border-0 file:bg-teal-700 file:px-3 file:py-1.5 file:text-sm file:font-medium file:text-white"
                  onChange={(e) => {
                    const file = e.target.files?.[0]
                    if (file) onUpload(s.slot, file)
                    e.target.value = '' // so choosing the same file again still counts
                  }}
                />
                {s.mediaId && <Button disabled={busySlot !== null && busySlot !== undefined} onClick={() => onClear(s.slot)}>{t('slot.remove')}</Button>}
              </div>
            </Card>
          </li>
        ))}
      </ul>
    </div>
  )
}
