import { useT } from '../i18n/I18n'

interface Props {
  onContinue: () => void
  onStartNew: () => void
}

/** Shown when a phone that already has a game scans the hunt's start code again. */
export function StartChoiceScreen({ onContinue, onStartNew }: Props) {
  const t = useT()
  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col justify-center gap-6 p-6">
      <h1 className="text-3xl font-bold text-teal-800">{t('choice.title')}</h1>
      <p className="text-lg text-slate-600">{t('choice.help')}</p>
      <button type="button" onClick={onContinue} className="rounded-lg bg-teal-700 px-4 py-4 text-lg font-semibold text-white active:bg-teal-800">
        {t('choice.continue')}
      </button>
      <button type="button" onClick={onStartNew} className="rounded-lg bg-white px-4 py-4 text-lg font-semibold text-teal-800 ring-1 ring-teal-700 active:bg-teal-50">
        {t('choice.startNew')}
      </button>
    </main>
  )
}
