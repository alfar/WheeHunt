import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'
import { BlocksI18nProvider } from 'wheehunts-blocks'
import { da } from './da'
import { en } from './en'

export type Locale = 'da' | 'en'
export type MessageKey = keyof typeof da
export type Translate = (key: MessageKey, params?: Record<string, string | number>) => string

const catalogues: Record<Locale, Record<MessageKey, string>> = { da, en }
const storageKey = 'wheehunts.locale'

function initialLocale(): Locale {
  try {
    const stored = localStorage.getItem(storageKey)
    if (stored === 'da' || stored === 'en') return stored
  } catch {
    // storage unavailable
  }
  return 'da'
}

interface I18nValue {
  locale: Locale
  setLocale: (locale: Locale) => void
  t: Translate
}

const I18nContext = createContext<I18nValue | null>(null)

export function I18nProvider({ children, locale: fixed }: { children: ReactNode; locale?: Locale }) {
  const [chosen, setChosen] = useState<Locale>(initialLocale)
  const locale = fixed ?? chosen

  const setLocale = useCallback((next: Locale) => {
    setChosen(next)
    try {
      localStorage.setItem(storageKey, next)
    } catch {
      // storage unavailable
    }
  }, [])

  const value = useMemo<I18nValue>(() => ({
    locale,
    setLocale,
    t: (key, params) => {
      const text = catalogues[locale][key] ?? key
      return params ? text.replace(/\{(\w+)\}/g, (_, name: string) => String(params[name] ?? `{${name}}`)) : text
    },
  }), [locale, setLocale])

  // The shared blocks (the scene preview) speak the editor's language too.
  return (
    <I18nContext.Provider value={value}>
      <BlocksI18nProvider locale={locale}>{children}</BlocksI18nProvider>
    </I18nContext.Provider>
  )
}

export function useI18n(): I18nValue {
  const value = useContext(I18nContext)
  if (!value) throw new Error('useI18n needs an I18nProvider')
  return value
}

export const useT = (): Translate => useI18n().t
