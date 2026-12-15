import { useEffect, useState } from 'react'
import { useApi } from '../../api/ApiContext'
import { ErrorBanner, Loading } from '../../components/ui'
import { useLoad } from '../../hooks/useLoad'
import { useT } from '../../i18n/I18n'
import { readPlayerUrl } from '../../playerUrl'
import { navigate } from '../../router'
import { CardsDocument, CompanionsDocument, ResetDocument, RunbookDocument, SetupDocument, StartDocument, TestDocument } from './documents'
import type { PrintData } from './Paper'

/**
 * The print pages, on their own screens without the editor's navigation: `/hunts/:id/print/:doc` shows one document.
 * Each document is laid out for paper, so printing the page prints the
 * document and nothing else. The list of documents is in the Play dialog of the editor; the bare print address goes back there.
 */
export function PrintRoutes({ huntId, doc }: { huntId: string; doc?: string }) {
  const api = useApi()
  const t = useT()
  const [playerUrl] = useState(readPlayerUrl)
  const loaded = useLoad(async () => ({ hunt: await api.getHunt(huntId) }), huntId)
  const known = doc !== undefined && ['start', 'cards', 'setup', 'runbook', 'reset', 'companions', 'test'].includes(doc)

  useEffect(() => { if (!known) navigate(`/hunts/${huntId}`) }, [known, huntId])

  if (!known) return null
  if (loaded.state === 'loading') return <div className="p-6"><Loading /></div>
  if (loaded.state === 'error') return <div className="p-6"><ErrorBanner error={loaded.error} title={t('common.loadFailed')} onRetry={loaded.reload} /></div>

  const data: PrintData = { ...loaded.data, playerUrl }
  return <PrintScreen data={data} doc={doc} />
}

/** Which document is shown. Separate from loading, so it can be shown with data that is already at hand. */
export function PrintScreen({ data, doc }: { data: PrintData; doc?: string }) {
  switch (doc) {
    case 'start': return <StartDocument data={data} />
    case 'cards': return <CardsDocument data={data} />
    case 'setup': return <SetupDocument data={data} />
    case 'runbook': return <RunbookDocument data={data} />
    case 'reset': return <ResetDocument data={data} />
    case 'companions': return <CompanionsDocument data={data} />
    case 'test': return <TestDocument data={data} />
    default: return null
  }
}
