import { ArrowLeftIcon } from '@heroicons/react/24/outline'
import type { ReactNode } from 'react'
import type { Hunt } from '../../api/types'
import { Button } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { Link } from '../../router'

export interface PrintData {
  hunt: Hunt
  playerUrl: string
}

/** The frame of every document: a toolbar that is not printed, then the paper. */
export function Paper({ huntId, backTo, children, toolbar }: { huntId: string; backTo?: string; children: ReactNode; toolbar?: ReactNode }) {
  const t = useT()
  return (
    <div className="min-h-screen bg-slate-100 print:bg-white">
      <div className="mx-auto flex max-w-[210mm] flex-wrap items-center gap-3 px-4 py-3 print:hidden">
        <Link to={backTo ?? `/hunts/${huntId}`} className="inline-flex items-center gap-1 text-sm text-teal-700 hover:underline"><ArrowLeftIcon className="size-4" aria-hidden="true" />{t('print.back')}</Link>
        <div className="flex flex-1 flex-wrap items-center gap-4">{toolbar}</div>
        <Button variant="primary" onClick={() => window.print()}>{t('print.print')}</Button>
        <p className="w-full text-xs text-slate-500">{t('print.settings')}</p>
      </div>
      <main className="mx-auto max-w-[210mm] bg-white p-[10mm] text-slate-900 shadow-sm print:max-w-none print:p-0 print:shadow-none">{children}</main>
    </div>
  )
}
