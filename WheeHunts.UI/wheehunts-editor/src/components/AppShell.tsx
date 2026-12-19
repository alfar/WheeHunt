import type { ReactNode } from 'react'
import type { CurrentUser } from '../api/types'
import { useI18n, type Locale } from '../i18n/I18n'
import { Link, useRoute } from '../router'
import { Button } from './ui'

/** The frame around every page: app name, language switch and the signed-in author. */
export function AppShell({ user, onSignOut, children, wide = false }: {
  user: CurrentUser | null
  onSignOut: () => void
  children: ReactNode
  /** The page uses the whole window and scrolls inside itself (the plan editor), instead of a narrow column. */
  wide?: boolean
}) {
  const { t, locale, setLocale } = useI18n()
  const [first] = useRoute()
  // The home page is the hunt list.
  const section = first === 'blueprints' ? 'blueprints' : first === undefined || first === 'hunts' ? 'hunts' : null
  return (
    <div className={`bg-slate-50 text-slate-800 ${wide ? 'flex h-screen flex-col' : 'min-h-screen'}`}>
      <header className="shrink-0 border-b border-slate-200 bg-white">
        <div className={`flex items-center justify-between gap-4 px-4 py-3 ${wide ? '' : 'mx-auto max-w-4xl'}`}>
          <Link to="/" className="text-lg font-bold text-teal-800">{t('app.name')}</Link>
          {user && (
            <nav aria-label={t('nav.main')} className="flex flex-1 items-center gap-1 text-sm">
              <NavLink to="/hunts" current={section === 'hunts'}>{t('nav.hunts')}</NavLink>
              <NavLink to="/blueprints" current={section === 'blueprints'}>{t('nav.blueprints')}</NavLink>
            </nav>
          )}
          <div className="flex items-center gap-3 text-sm">
            <select
              aria-label="Language"
              className="rounded border border-slate-300 bg-white px-2 py-1"
              value={locale}
              onChange={(e) => setLocale(e.target.value as Locale)}
            >
              <option value="da">Dansk</option>
              <option value="en">English</option>
            </select>
            {user && (
              <>
                <span className="text-slate-600">{user.displayName}</span>
                <Button variant="ghost" onClick={onSignOut}>{t('nav.signOut')}</Button>
              </>
            )}
          </div>
        </div>
      </header>
      <main className={wide ? 'flex min-h-0 flex-1 flex-col' : 'mx-auto max-w-4xl px-4 py-6'}>{children}</main>
    </div>
  )
}

function NavLink({ to, current, children }: { to: string; current: boolean; children: ReactNode }) {
  return (
    <Link
      to={to}
      aria-current={current ? 'page' : undefined}
      className={`rounded-md px-3 py-1.5 font-medium ${current ? 'bg-teal-50 text-teal-800' : 'text-slate-600 hover:bg-slate-100'}`}
    >
      {children}
    </Link>
  )
}
