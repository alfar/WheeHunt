import { useState } from 'react'
import { useApi } from '../../api/ApiContext'
import { Button, Card, ErrorBanner, TextInput } from '../../components/ui'
import { useAction } from '../../hooks/useAction'
import { useT } from '../../i18n/I18n'

/** Sign in or register. `onSignedIn` runs after the server has set the cookie. */
export function AuthPage({ onSignedIn }: { onSignedIn: () => void }) {
  const api = useApi()
  const t = useT()
  const action = useAction()
  const [registering, setRegistering] = useState(false)
  const [email, setEmail] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [password, setPassword] = useState('')

  const submit = async () => {
    const ok = await action.run(async () => {
      if (registering) await api.register(email, displayName, password)
      else await api.login(email, password)
      return true
    })
    if (ok) onSignedIn()
  }

  return (
    <div className="mx-auto mt-16 max-w-sm">
      <Card>
        <h1 className="mb-4 text-xl font-bold text-slate-900">{registering ? t('auth.register') : t('auth.login')}</h1>
        <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); void submit() }}>
          <TextInput label={t('auth.email')} type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} />
          {registering && <TextInput label={t('auth.displayName')} autoComplete="nickname" value={displayName} onChange={(e) => setDisplayName(e.target.value)} />}
          <TextInput
            label={t('auth.password')} type="password"
            autoComplete={registering ? 'new-password' : 'current-password'}
            value={password} onChange={(e) => setPassword(e.target.value)}
          />
          {action.error && <ErrorBanner error={action.error} />}
          <Button type="submit" variant="primary" disabled={action.busy}>{registering ? t('auth.register') : t('auth.login')}</Button>
        </form>
        <Button variant="ghost" className="mt-3 w-full" onClick={() => setRegistering(!registering)}>
          {registering ? t('auth.toLogin') : t('auth.toRegister')}
        </Button>
      </Card>
    </div>
  )
}
