import { useState } from 'react'
import { useT } from '../i18n/I18n'

interface Props {
  /** Tries to join. Resolves with an error message to show, or null when it worked. */
  onJoin: (code: string) => Promise<string | null>
  /** A card was scanned before the phone joined: say that it will open after joining. */
  hasPendingCard?: boolean
  /** From a scanned join QR that did not work: the code it carried and why it failed. */
  initialCode?: string
  initialError?: string | null
}

export function JoinScreen({ onJoin, hasPendingCard = false, initialCode = '', initialError = null }: Props) {
  const t = useT()
  const [code, setCode] = useState(initialCode.toUpperCase())
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(initialError)

  const submit = async () => {
    setBusy(true)
    setError(await onJoin(code))
    setBusy(false)
  }

  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col justify-center gap-6 p-6">
      <h1 className="text-4xl font-bold text-teal-800">{t('join.title')}</h1>
      <p className="text-lg text-slate-600">{hasPendingCard ? t('join.pendingCard') : t('join.help')}</p>
      <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); void submit() }}>
        <label className="flex flex-col gap-1 text-sm font-medium text-slate-700">
          {t('join.code')}
          <input
            value={code}
            onChange={(e) => setCode(e.target.value.toUpperCase())}
            maxLength={8}
            autoCapitalize="characters"
            autoComplete="off"
            autoCorrect="off"
            spellCheck={false}
            inputMode="text"
            className="rounded-lg border border-slate-300 bg-white px-4 py-4 text-center font-mono text-3xl tracking-[0.3em] focus:border-teal-600 focus:outline-2 focus:outline-teal-600"
          />
        </label>
        {error && <p role="alert" className="text-base text-red-700">{error}</p>}
        <button
          type="submit"
          disabled={busy || code.trim().length < 4}
          className="rounded-lg bg-teal-700 px-4 py-4 text-lg font-semibold text-white active:bg-teal-800 disabled:bg-teal-300"
        >
          {t('join.button')}
        </button>
      </form>
    </main>
  )
}
