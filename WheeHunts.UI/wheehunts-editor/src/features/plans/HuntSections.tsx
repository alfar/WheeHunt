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
import { DOCUMENTS } from '../print/documentList'

interface Props {
  hunt: Hunt
  /** Called after something on the hunt changed on the server, so the page loads it again. */
  onChanged: () => void
}

export type PlayTab = 'games' | 'print'

/**
 * What is needed to play a hunt, in two groups. `games`: the start code and the games that run. `print`: everything
 * to print, including the QR card of each scene. They are the two tabs of the Play dialog.
 */
export function HuntPlaySections({ hunt, onChanged, tab }: Props & { tab: PlayTab }) {
  // One address for every QR on the page; it is remembered in the browser.
  const [playerUrl, setPlayerUrl] = useState(readPlayerUrl)
  if (tab === 'print') return <PrintablesSection hunt={hunt} />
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
    <div data-tour="play-start">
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
    <div data-tour="play-sessions">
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

/** Everything to print, as cards to click: each opens its document on a paper page. */
function PrintablesSection({ hunt }: { hunt: Hunt }) {
  const t = useT()
  return (
    <div className="flex flex-col gap-4">
      <ul className="grid grid-cols-2 gap-3 lg:grid-cols-3">
        {DOCUMENTS.map((d) => (
          <li key={d.id}>
            <Link
              to={`/hunts/${hunt.id}/print/${d.id}`}
              className="flex aspect-5/4 flex-col gap-2 rounded-lg border border-slate-200 bg-white p-4 hover:border-teal-600 hover:bg-teal-50 focus:outline-2 focus:outline-teal-600"
            >
              <span className="font-semibold text-slate-900">{t(d.title)}</span>
              <span className="text-sm text-slate-600">{t(d.help)}</span>
            </Link>
          </li>
        ))}
      </ul>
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
