import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import { ErrorBanner, Loading } from '../../components/ui'
import { useLoad } from '../../hooks/useLoad'
import { useT, type MessageKey } from '../../i18n/I18n'
import { readPlayerUrl } from '../../playerUrl'
import { Link } from '../../router'
import { CardsDocument, CompanionsDocument, FragmentsDocument, ResetDocument, RunbookDocument, SetupDocument, StartDocument, TestDocument } from './documents'
import { Paper, type PrintData } from './Paper'

/** The documents a parent can print, in the order they are needed. */
export const DOCUMENTS = [
  { id: 'test', title: 'print.doc.test', help: 'print.doc.test.help' },
  { id: 'start', title: 'print.doc.start', help: 'print.doc.start.help' },
  { id: 'cards', title: 'print.doc.cards', help: 'print.doc.cards.help' },
  { id: 'fragments', title: 'print.doc.fragments', help: 'print.doc.fragments.help' },
  { id: 'companions', title: 'print.doc.companions', help: 'print.doc.companions.help' },
  { id: 'setup', title: 'print.doc.setup', help: 'print.doc.setup.help' },
  { id: 'runbook', title: 'print.doc.runbook', help: 'print.doc.runbook.help' },
  { id: 'reset', title: 'print.doc.reset', help: 'print.doc.reset.help' },
] as const satisfies readonly { id: string; title: MessageKey; help: MessageKey }[]

/**
 * The print pages, on their own screens without the editor's navigation: `/hunts/:id/print` lists the
 * documents, `/hunts/:id/print/:doc` shows one (`fragments` takes a scene id after it). Each document is laid out
 * for paper, so printing the page prints the document and nothing else.
 */
export function PrintRoutes({ huntId, doc, extra }: { huntId: string; doc?: string; extra?: string }) {
  const api = useApi()
  const t = useT()
  const [playerUrl] = useState(readPlayerUrl)
  const loaded = useLoad(async () => ({ hunt: await api.getHunt(huntId) }), huntId)

  if (loaded.state === 'loading') return <div className="p-6"><Loading /></div>
  if (loaded.state === 'error') return <div className="p-6"><ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} /></div>

  const data: PrintData = { ...loaded.data, playerUrl }
  return <PrintScreen data={data} doc={doc} sceneId={extra} />
}

/** Which document is shown. Separate from loading, so it can be shown with data that is already at hand. */
export function PrintScreen({ data, doc, sceneId }: { data: PrintData; doc?: string; sceneId?: string }) {
  switch (doc) {
    case 'start': return <StartDocument data={data} />
    case 'cards': return <CardsDocument data={data} />
    case 'fragments': return <FragmentsDocument data={data} sceneId={sceneId} />
    case 'setup': return <SetupDocument data={data} />
    case 'runbook': return <RunbookDocument data={data} />
    case 'reset': return <ResetDocument data={data} />
    case 'companions': return <CompanionsDocument data={data} />
    case 'test': return <TestDocument data={data} />
    default: return <PrintIndex data={data} />
  }
}

function PrintIndex({ data }: { data: PrintData }) {
  const t = useT()
  return (
    <Paper huntId={data.hunt.id}>
      <h1 className="text-2xl font-bold">{t('print.title')}</h1>
      <p className="mt-1 text-slate-600">{data.hunt.title}</p>
      <p className="mt-4 text-sm text-slate-600">{t('print.intro')}</p>
      <ul className="mt-6 flex flex-col gap-3">
        {DOCUMENTS.map((d) => (
          <li key={d.id} className="rounded-lg border border-slate-200 p-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="max-w-prose">
                <h2 className="font-semibold">{t(d.title)}</h2>
                <p className="text-sm text-slate-600">{t(d.help)}</p>
              </div>
              {d.id !== 'fragments' && <Link to={`/hunts/${data.hunt.id}/print/${d.id}`} className="rounded-md bg-teal-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-teal-800">{t('common.open')}</Link>}
            </div>
            {d.id === 'fragments' && (
              <ul className="mt-2 flex flex-wrap gap-2">
                {data.hunt.scenes.map((s) => (
                  <li key={s.id}>
                    <Link to={`/hunts/${data.hunt.id}/print/fragments/${s.id}`} className="inline-block rounded-md px-2 py-1 text-sm text-teal-800 ring-1 ring-teal-300 hover:bg-teal-50">{s.title || t('print.sceneUntitled')}</Link>
                  </li>
                ))}
              </ul>
            )}
          </li>
        ))}
      </ul>
    </Paper>
  )
}
