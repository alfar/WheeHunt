import { MapIcon, PlusIcon, PuzzlePieceIcon } from '@heroicons/react/24/outline'
import { useState, type ComponentType, type ReactNode, type SVGProps } from 'react'
import { useApi } from '../../api/ApiContext'
import type { ApiError } from '../../api/ApiError'
import { Button, Card, ErrorBanner, Loading, SectionTitle } from '../../components/ui'
import { useLoad } from '../../hooks/useLoad'
import { useT, type MessageKey } from '../../i18n/I18n'
import { Link } from '../../router'
import { NewPlanDialog } from './NewPlanDialog'

/** `/hunts`: the author's hunts. With none, a large panel invites them to make the first. */
export function HuntsPage() {
  const api = useApi()
  const t = useT()
  const hunts = useLoad(() => api.listHunts(), 'hunts')
  const [creating, setCreating] = useState(false)

  return (
    <ListPage
      title={t('home.hunts')}
      newLabel={t('home.newHunt')}
      onNew={() => setCreating(true)}
      state={hunts.state}
      error={hunts.state === 'error' ? hunts.error : null}
      onRetry={hunts.reload}
      cards={hunts.state === 'ready' ? hunts.data.map((h) => (
        <PlanCard key={h.id} to={`/hunts/${h.id}`} title={h.title} sceneCount={h.sceneCount} />
      )) : []}
      dialog={<NewPlanDialog kind="hunt" open={creating} onClose={() => setCreating(false)} />}
      empty={{ icon: MapIcon, title: 'home.noHunts.title', body: 'home.noHunts.body', cta: 'home.noHunts.cta' }}
    />
  )
}

/** `/blueprints`: only the author's own, which are the only ones they can edit. Others' published ones are found when creating. */
export function BlueprintsPage() {
  const api = useApi()
  const t = useT()
  const blueprints = useLoad(() => api.listBlueprints({ scope: 'mine' }), 'blueprints')
  const [creating, setCreating] = useState(false)

  return (
    <ListPage
      title={t('home.blueprints')}
      help={t('home.blueprintsHelp')}
      newLabel={t('home.newBlueprint')}
      onNew={() => setCreating(true)}
      state={blueprints.state}
      error={blueprints.state === 'error' ? blueprints.error : null}
      onRetry={blueprints.reload}
      cards={blueprints.state === 'ready' ? blueprints.data.map((b) => (
        <PlanCard key={b.id} to={`/blueprints/${b.id}`} title={b.title} description={b.description} sceneCount={b.sceneCount} isPublic={b.isPublic} />
      )) : []}
      dialog={<NewPlanDialog kind="blueprint" open={creating} onClose={() => setCreating(false)} />}
      empty={{ icon: PuzzlePieceIcon, title: 'home.noBlueprints.title', body: 'home.noBlueprints.body', cta: 'home.noBlueprints.cta' }}
    />
  )
}

interface EmptyText {
  icon: ComponentType<SVGProps<SVGSVGElement>>
  title: MessageKey
  body: MessageKey
  cta: MessageKey
}

/** Heading with the "new" button, then the cards, or the big call to action when there are none. */
function ListPage({ title, help, newLabel, onNew, state, error, onRetry, cards, dialog, empty }: {
  title: string
  help?: string
  newLabel: string
  onNew: () => void
  state: 'loading' | 'error' | 'ready'
  error: ApiError | null
  onRetry: () => void
  cards: ReactNode[]
  /** Always mounted, so the empty panel's button can open it too. */
  dialog: ReactNode
  empty: EmptyText
}) {
  const t = useT()
  const none = state === 'ready' && cards.length === 0
  const Icon = empty.icon
  return (
    <section className="flex flex-col gap-4">
      <SectionTitle
        help={help}
        action={state === 'ready' && !none ? <Button variant="primary" onClick={onNew}><PlusIcon className="size-4" aria-hidden="true" />{newLabel}</Button> : undefined}
      >
        {title}
      </SectionTitle>

      {state === 'loading' && <Loading />}
      {error && <ErrorBanner error={error} title={t('common.loadFailed')} onRetry={onRetry} />}
      {none && (
        <Card className="flex flex-col items-center gap-4 px-6 py-16 text-center">
          <Icon className="size-16 text-teal-700" aria-hidden="true" />
          <h2 className="text-2xl font-semibold text-slate-900">{t(empty.title)}</h2>
          <p className="max-w-lg text-base text-slate-600">{t(empty.body)}</p>
          <Button variant="primary" className="mt-2 px-6! py-3! text-base!" onClick={onNew}>
            <PlusIcon className="size-5" aria-hidden="true" />{t(empty.cta)}
          </Button>
        </Card>
      )}
      {state === 'ready' && !none && <ul className="grid gap-3 sm:grid-cols-2">{cards}</ul>}
      {dialog}
    </section>
  )
}

function PlanCard({ to, title, description, sceneCount, isPublic }: {
  to: string
  title: string
  description?: string | null
  sceneCount: number
  isPublic?: boolean
}) {
  const t = useT()
  return (
    <li>
      <Link to={to} className="block rounded-lg border border-slate-200 bg-white p-4 shadow-sm hover:border-teal-600">
        <p className="mb-1 font-semibold text-slate-900">{title || t('common.untitled')}</p>
        {description && <p className="mb-2 line-clamp-2 text-sm text-slate-600">{description}</p>}
        <p className="text-xs text-slate-500">
          {t('common.sceneCount', { count: sceneCount })}
          {isPublic && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-teal-800">{t('home.public')}</span>}
        </p>
      </Link>
    </li>
  )
}
