import { useApi } from '../../api/ApiContext'
import type { Session } from '../../api/types'
import { Button, Card, ConfirmButton, ErrorBanner, Loading, SectionTitle } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { Link, navigate } from '../../router'

export function HuntPage({ huntId }: { huntId: string }) {
  const api = useApi()
  const t = useT()
  const hunt = useLoad(() => api.getHunt(huntId), huntId)
  const sessions = useLoad(() => api.listSessions(huntId), huntId)
  const action = useAction()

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
        <SectionTitle action={
          <Button variant="primary" disabled={action.busy} onClick={() => void action.run(async () => { await api.startSession(huntId); sessions.reload() })}>
            {t('hunt.start')}
          </Button>
        }>{t('hunt.sessions')}</SectionTitle>
        {sessions.state === 'error' && <ErrorBanner error={sessions.error} onRetry={sessions.reload} />}
        {sessions.state === 'ready' && sessions.data.length === 0 && <p className="text-sm text-slate-500">{t('hunt.noSessions')}</p>}
        {sessions.state === 'ready' && (
          <ul className="flex flex-col gap-3">
            {sessions.data.map((session) => (
              <SessionRow key={session.id} session={session} busy={action.busy}
                onEnd={() => void action.run(async () => { await api.endSession(session.id); sessions.reload() })} />
            ))}
          </ul>
        )}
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
                <th className="py-1 font-medium">{t('hunt.token')}</th>
              </tr>
            </thead>
            <tbody>
              {data.entryPoints.map((card) => (
                <tr key={card.id} className="border-b border-slate-100 last:border-0">
                  <td className="py-1.5 pr-4">{card.sceneTitle}</td>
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

function SessionRow({ session, busy, onEnd }: { session: Session; busy: boolean; onEnd: () => void }) {
  const t = useT()
  const active = session.status === 'Active'
  return (
    <li className="flex items-center justify-between gap-4 rounded-lg border border-slate-200 bg-white p-4">
      <div>
        <p className="text-xs text-slate-500">{t('hunt.joinCode')}</p>
        <p className={`font-mono text-4xl font-bold tracking-widest ${active ? 'text-teal-700' : 'text-slate-400'}`}>{session.joinCode}</p>
      </div>
      <div className="text-right text-sm text-slate-600">
        <p>{t('hunt.status')}: {session.status}</p>
        <p>{t('hunt.devices', { count: session.deviceCount })}</p>
        {active && <Button className="mt-2" disabled={busy} onClick={onEnd}>{t('hunt.end')}</Button>}
      </div>
    </li>
  )
}
