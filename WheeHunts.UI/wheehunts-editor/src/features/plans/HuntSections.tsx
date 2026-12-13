import { useState } from 'react'
import { QRCodeSVG } from 'qrcode.react'
import { useApi } from '../../api/ApiContext'
import type { Hunt, Session } from '../../api/types'
import { Button, Card, ErrorBanner, SectionTitle, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { joinLink, readPlayerUrl, savePlayerUrl, startLink } from '../../playerUrl'
import { Link } from '../../router'
import { formatCode } from '../print/derive'

interface Props {
  hunt: Hunt
  /** Called after something on the hunt changed on the server, so the page loads it again. */
  onChanged: () => void
}

export type PlayTab = 'games' | 'cards'

/**
 * What is needed to play a hunt, in two groups. `games`: the start code and the games that run. `cards`: the printables
 * and the scene cards. They are the two tabs of the Play dialog.
 */
export function HuntPlaySections({ hunt, onChanged, tab }: Props & { tab: PlayTab }) {
  // One address for every QR on the page; it is remembered in the browser.
  const [playerUrl, setPlayerUrl] = useState(readPlayerUrl)
  if (tab === 'cards') {
    return (
      <div className="flex flex-col gap-8">
        <PrintSection hunt={hunt} />
        <CardsSection hunt={hunt} onChanged={onChanged} />
      </div>
    )
  }
  return (
    <div className="grid gap-8 md:grid-cols-2">
      <StartSection hunt={hunt} playerUrl={playerUrl} onPlayerUrl={(url) => { setPlayerUrl(url); savePlayerUrl(url) }} onChanged={onChanged} />
      <SessionsSection hunt={hunt} playerUrl={playerUrl} />
    </div>
  )
}

/** The code that starts a new game: one QR for the whole hunt, and how many games may run at once. */
function StartSection({ hunt, playerUrl, onPlayerUrl, onChanged }: Props & { playerUrl: string; onPlayerUrl: (url: string) => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [max, setMax] = useState(String(hunt.maxActiveSessions))
  const link = startLink(playerUrl, hunt.startToken)
  const parsed = Number(max)
  const valid = Number.isInteger(parsed) && parsed >= 1 && parsed <= 50

  return (
    <div>
      <SectionTitle help={t('hunt.newSessionHelp')}>{t('hunt.newSession')}</SectionTitle>
      <Card className="flex flex-col gap-4">
        <div className="max-w-md">
          <TextInput
            label={t('hunt.playerUrl')}
            hint={t('hunt.playerUrlHelp')}
            value={playerUrl}
            inputMode="url"
            onChange={(e) => onPlayerUrl(e.target.value)}
          />
        </div>
        <div className="flex flex-wrap items-center gap-6">
          {link && (
            <div className="flex flex-col items-center gap-1">
              {/* The white padding is the QR's quiet zone: without it, some cameras cannot find the code. */}
              <div className="rounded bg-white p-2 ring-1 ring-slate-200">
                <QRCodeSVG value={link} size={144} level="M" title={t('hunt.scanToStart')} />
              </div>
              <p className="text-xs text-slate-500">{t('hunt.scanToStart')}</p>
            </div>
          )}
          <div className="flex flex-col gap-3">
            <Button
              disabled={action.busy}
              onClick={() => {
                if (window.confirm(t('hunt.regenerateConfirm'))) void action.run(async () => { await api.regenerateStartToken(hunt.id); onChanged() })
              }}
            >
              {t('hunt.regenerate')}
            </Button>
            <div className="flex items-end gap-2">
              <div className="w-40">
                <TextInput
                  label={t('hunt.maxSessions')}
                  hint={t('hunt.maxSessionsHelp')}
                  type="number"
                  min={1}
                  max={50}
                  value={max}
                  onChange={(e) => setMax(e.target.value)}
                />
              </div>
              <Button
                disabled={action.busy || !valid || parsed === hunt.maxActiveSessions}
                onClick={() => void action.run(async () => { await api.setMaxActiveSessions(hunt.id, parsed); onChanged() })}
              >
                {t('common.save')}
              </Button>
            </div>
          </div>
        </div>
        {action.error && <ErrorBanner error={action.error} />}
      </Card>
    </div>
  )
}

/** The author's own test games, with the code to join each (the players' phones join a game that is already running). */
function SessionsSection({ hunt, playerUrl }: { hunt: Hunt; playerUrl: string }) {
  const api = useApi()
  const t = useT()
  const sessions = useLoad(() => api.listSessions(hunt.id), hunt.id)
  const action = useAction()
  // At most one join QR is on screen, and only when asked for: a phone camera picks the wrong one when there are two.
  const [qrSessionId, setQrSessionId] = useState<string | null>(null)

  return (
    <div>
      <SectionTitle action={
        <Button variant="primary" disabled={action.busy} onClick={() => void action.run(async () => { await api.startSession(hunt.id); sessions.reload() })}>
          {t('hunt.start')}
        </Button>
      }>{t('hunt.sessions')}</SectionTitle>
      {action.error && <div className="mb-3"><ErrorBanner error={action.error} /></div>}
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
  )
}

function PrintSection({ hunt }: { hunt: Hunt }) {
  const t = useT()
  return (
    <div>
      <SectionTitle
        help={t('hunt.printHelp')}
        action={<Link to={`/hunts/${hunt.id}/print`} className="rounded-md bg-teal-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-teal-800">{t('common.open')}</Link>}
      >
        {t('hunt.print')}
      </SectionTitle>
    </div>
  )
}

/** One QR code per scene, to place in the real world. The cards follow the scenes by themselves; this only shows them. */
function CardsSection({ hunt, onChanged }: Props) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  return (
    <div>
      <SectionTitle
        help={t('hunt.cardsHelp')}
        action={
          <Button disabled={action.busy} onClick={() => void action.run(async () => { await api.syncEntryPoints(hunt.id); onChanged() })}>
            {t('hunt.sync')}
          </Button>
        }
      >
        {t('hunt.cards')}
      </SectionTitle>
      {action.error && <div className="mb-3"><ErrorBanner error={action.error} /></div>}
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
            {hunt.entryPoints.map((card) => (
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
