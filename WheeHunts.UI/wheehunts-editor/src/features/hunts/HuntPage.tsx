import { useState } from 'react'
import { QRCodeSVG } from 'qrcode.react'
import { useApi } from '../../api/ApiContext'
import type { Session } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, Loading, SectionTitle, TextInput } from '../../components/ui'
import { joinLink, readPlayerUrl, savePlayerUrl } from '../../playerUrl'
import { formatCode } from '../print/derive'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'
import { ValidationList } from '../flow/ValidationList'
import { HuntSlots } from './HuntSlots'

export function HuntPage({ huntId }: { huntId: string }) {
  const api = useApi()
  const t = useT()
  const hunt = useLoad(() => api.getHunt(huntId), huntId)
  const sessions = useLoad(() => api.listSessions(huntId), huntId)
  const action = useAction()
  const photoAction = useAction()
  const [busySlot, setBusySlot] = useState<string | null>(null)
  const [playerUrl, setPlayerUrl] = useState(readPlayerUrl)
  // At most one join QR is on screen, and only when asked for: a phone camera picks the wrong one when there are two.
  const [qrSessionId, setQrSessionId] = useState<string | null>(null)

  if (hunt.state === 'loading') return <Loading />
  if (hunt.state === 'error') return <ErrorBanner error={hunt.error} title={t('common.loadFailed')} onRetry={hunt.reload} />

  const data = hunt.data
  return (
    <div className="flex flex-col gap-8">
      <div>
        <Link to={`/plans/${data.blueprintId}`} className="text-sm text-teal-700 hover:underline">← {t('hunt.plan')}</Link>
        <h1 className="mt-2 text-2xl font-bold text-slate-900">{data.name}</h1>
      </div>

      {action.error && <ErrorBanner error={action.error} />}

      <div>
        <SectionTitle>{t('hunt.checks')}</SectionTitle>
        <ValidationList issues={data.issues} emptyText={t('hunt.ready')} />
      </div>

      <div>
        <SectionTitle>{t('hunt.slots')}</SectionTitle>
        <p className="mb-3 text-sm text-slate-600">{t('hunt.slotsHelp')}</p>
        <HuntSlots
          slots={data.slots}
          photoUrl={(id) => api.mediaUrl(id, 'thumb')}
          busySlot={busySlot}
          error={photoAction.error}
          onUpload={(slot, file) => void photoAction.run(async () => {
            setBusySlot(slot)
            try {
              // The photo is a private upload (it shows a real home); the hunt only ever holds its id.
              const photo = await api.uploadImage(file, 'private')
              await api.setHuntSlotPhoto(huntId, slot, photo.id)
              hunt.reload()
            } finally {
              setBusySlot(null)
            }
          })}
          onClear={(slot) => void photoAction.run(async () => {
            setBusySlot(slot)
            try {
              await api.clearHuntSlotPhoto(huntId, slot)
              hunt.reload()
            } finally {
              setBusySlot(null)
            }
          })}
        />
      </div>

      <div>
        <SectionTitle action={
          <Button variant="primary" disabled={action.busy} onClick={() => void action.run(async () => { await api.startSession(huntId); sessions.reload() })}>
            {t('hunt.start')}
          </Button>
        }>{t('hunt.sessions')}</SectionTitle>
        <div className="mb-4 max-w-md">
          <TextInput
            label={t('hunt.playerUrl')}
            hint={t('hunt.playerUrlHelp')}
            value={playerUrl}
            inputMode="url"
            onChange={(e) => { setPlayerUrl(e.target.value); savePlayerUrl(e.target.value) }}
          />
        </div>
        {sessions.state === 'error' && <ErrorBanner error={sessions.error} onRetry={sessions.reload} />}
        {sessions.state === 'ready' && sessions.data.length === 0 && <p className="text-sm text-slate-500">{t('hunt.noSessions')}</p>}
        {sessions.state === 'ready' && (
          <ul className="flex flex-col gap-3">
            {sessions.data.map((session) => (
              <SessionRow key={session.id} session={session} playerUrl={playerUrl} showQr={session.id === qrSessionId}
                onToggleQr={() => setQrSessionId(session.id === qrSessionId ? null : session.id)} busy={action.busy}
                onEnd={() => void action.run(async () => { await api.endSession(session.id); sessions.reload() })} />
            ))}
          </ul>
        )}
      </div>

      <div>
        <SectionTitle action={<Link to={`/hunts/${huntId}/print`} className="rounded-md bg-teal-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-teal-800">{t('common.open')}</Link>}>{t('hunt.print')}</SectionTitle>
        <p className="text-sm text-slate-600">{t('hunt.printHelp')}</p>
      </div>

      <div>
        <SectionTitle action={
          <Button disabled={action.busy} onClick={() => void action.run(async () => { await api.syncEntryPoints(huntId); hunt.reload() })}>
            {t('hunt.sync')}
          </Button>
        }>{t('hunt.cards')}</SectionTitle>
        <p className="mb-3 text-sm text-slate-600">{t('hunt.cardsHelp')}</p>
        <Card className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead>
              <tr className="border-b border-slate-200 text-slate-500">
                <th className="py-1 pr-4 font-medium">{t('plan.scenes')}</th>
                <th className="py-1 pr-4 font-medium">{t('hunt.code')}</th>
                <th className="py-1 font-medium">{t('hunt.token')}</th>
              </tr>
            </thead>
            <tbody>
              {data.entryPoints.map((card) => (
                <tr key={card.id} className="border-b border-slate-100 last:border-0">
                  <td className="py-1.5 pr-4">{card.sceneTitle}</td>
                  <td className="py-1.5 pr-4 font-mono text-xs font-bold tracking-widest">{formatCode(card.code)}</td>
                  <td className="py-1.5 font-mono text-xs">{card.token}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      </div>

      <div className="border-t border-slate-200 pt-4">
        <ConfirmButton disabled={action.busy} onConfirm={() => void action.run(async () => { await api.deleteHunt(huntId); navigate(`/plans/${data.blueprintId}`) })}>
          {t('hunt.delete')}
        </ConfirmButton>
      </div>
    </div>
  )
}

/** A running game: the code to read out, and a QR the kids scan with a phone camera to join without typing. */
export function SessionRow({ session, playerUrl, showQr, onToggleQr, busy, onEnd }: {
  session: Session; playerUrl: string; showQr: boolean; onToggleQr: () => void; busy: boolean; onEnd: () => void
}) {
  const t = useT()
  const active = session.status === 'Active'
  const link = active && showQr ? joinLink(playerUrl, session.joinCode) : null
  return (
    <li className="flex flex-wrap items-center justify-between gap-4 rounded-lg border border-slate-200 bg-white p-4">
      <div>
        <p className="text-xs text-slate-500">{t('hunt.joinCode')}</p>
        <p className={`font-mono text-4xl font-bold tracking-widest ${active ? 'text-teal-700' : 'text-slate-400'}`}>{session.joinCode}</p>
      </div>
      {link && (
        <div className="flex flex-col items-center gap-1">
          {/* The white padding is the QR's quiet zone: without it, some cameras cannot find the code. */}
          <div className="rounded bg-white p-2 ring-1 ring-slate-200">
            <QRCodeSVG value={link} size={144} level="M" title={t('hunt.scanToJoin')} />
          </div>
          <p className="text-xs text-slate-500">{t('hunt.scanToJoin')}</p>
        </div>
      )}
      <div className="text-right text-sm text-slate-600">
        <p>{t('hunt.status')}: {session.status}</p>
        <p>{t('hunt.devices', { count: session.deviceCount })}</p>
        {active && (
          <div className="mt-2 flex justify-end gap-2">
            <Button onClick={onToggleQr} aria-pressed={showQr}>{showQr ? t('hunt.hideQr') : t('hunt.showQr')}</Button>
            <Button disabled={busy} onClick={onEnd}>{t('hunt.end')}</Button>
          </div>
        )}
      </div>
    </li>
  )
}
