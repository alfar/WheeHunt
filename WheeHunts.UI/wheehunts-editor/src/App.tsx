import { useEffect, useMemo, useRef, useState } from 'react'
import { ApiProvider } from './api/ApiContext'
import { createHttpApi } from './api/httpApi'
import type { Api, CurrentUser } from './api/types'
import { AppShell } from './components/AppShell'
import { Loading } from './components/ui'
import { AuthPage } from './features/auth/AuthPage'
import { HuntPage } from './features/hunts/HuntPage'
import { PrintRoutes } from './features/print/PrintApp'
import { PlanListPage } from './features/plans/PlanListPage'
import { PlanPage } from './features/plans/PlanPage'
import { ScenePage } from './features/scene/ScenePage'
import { I18nProvider, useI18n } from './i18n/I18n'
import { navigate, useRoute } from './router'

export default function App() {
  return (
    <I18nProvider>
      <Editor />
    </I18nProvider>
  )
}

function Editor() {
  const { locale } = useI18n()
  const language = useRef(locale)
  useEffect(() => { language.current = locale }, [locale])

  // `undefined` while we ask the server who is signed in, `null` when nobody is.
  const [user, setUser] = useState<CurrentUser | null | undefined>(undefined)

  const api: Api = useMemo(
    () => createHttpApi({ getLanguage: () => language.current, onUnauthorized: () => setUser(null) }),
    [],
  )

  const refreshUser = () => api.me().then(setUser, () => setUser(null))
  useEffect(() => { void refreshUser() }, [])  // eslint-disable-line react-hooks/exhaustive-deps

  const signOut = async () => {
    await api.logout()
    setUser(null)
    navigate('/')
  }

  // The print pages are plain paper: no navigation around them. Not signed in, they fall back to the sign-in page.
  const [first, id, third, doc, extra] = useRoute()
  if (user && first === 'hunts' && id && third === 'print') {
    return (
      <ApiProvider api={api}>
        <PrintRoutes huntId={id} doc={doc} extra={extra} />
      </ApiProvider>
    )
  }

  return (
    <ApiProvider api={api}>
      <AppShell user={user ?? null} onSignOut={() => void signOut()}>
        {user === undefined ? <Loading /> : user === null ? <AuthPage onSignedIn={() => void refreshUser()} /> : <Routes />}
      </AppShell>
    </ApiProvider>
  )
}

/** Routes: / (plans), /plans/:id, /plans/:id/scenes/:sceneId, /hunts/:id (and /hunts/:id/print[/:doc[/:sceneId]], see Editor) */
export function Routes() {
  const [first, id, third, sceneId] = useRoute()

  if (first === 'plans' && id && third === 'scenes' && sceneId) return <ScenePage blueprintId={id} sceneId={sceneId} />
  if (first === 'plans' && id) return <PlanPage blueprintId={id} />
  if (first === 'hunts' && id) return <HuntPage huntId={id} />
  return <PlanListPage />
}
