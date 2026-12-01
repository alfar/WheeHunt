import type { ReactNode } from 'react'
import type { CurrentUser } from '../api/types'
import { useI18n, type Locale } from '../i18n/I18n'
import { Link } from '../router'
import { Button } from './ui'

/** The frame around every page: app name, language switch and the signed-in author. */
export function AppShell({ user, onSignOut, children }: { user: CurrentUser | null; onSignOut: () => void; children: ReactNode }) {
  const { t, locale, setLocale } = useI18n()
  return (
    <div className="min-h-screen bg-slate-50 text-slate-800">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-4xl items-center justify-between gap-4 px-4 py-3">
          <Link to="/" className="text-lg font-bold text-teal-800">{t('app.name')}</Link>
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
      <main className="mx-auto max-w-4xl px-4 py-6">{children}</main>
    </div>
  )
}
