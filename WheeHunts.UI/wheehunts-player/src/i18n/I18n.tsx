import { createContext, useContext, useMemo, type ReactNode } from 'react'
import { da } from './da'
import { en } from './en'

export type Locale = 'da' | 'en'
export type MessageKey = keyof typeof da
export type Translate = (key: MessageKey, params?: Record<string, string | number>) => string

const catalogues: Record<Locale, Record<MessageKey, string>> = { da, en }

/** Danish unless the phone is set to English. The player has no language switch: kids just play. */
export function detectLocale(): Locale {
  return typeof navigator !== 'undefined' && navigator.language.toLowerCase().startsWith('en') ? 'en' : 'da'
}

const I18nContext = createContext<{ locale: Locale; t: Translate } | null>(null)

export function I18nProvider({ children, locale = detectLocale() }: { children: ReactNode; locale?: Locale }) {
  const value = useMemo(() => ({
    locale,
    t: ((key, params) => {
      const text = catalogues[locale][key] ?? key
      return params ? text.replace(/\{(\w+)\}/g, (_, name: string) => String(params[name] ?? `{${name}}`)) : text
    }) as Translate,
  }), [locale])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

export function useI18n() {
  const value = useContext(I18nContext)
  if (!value) throw new Error('useI18n needs an I18nProvider')
  return value
}

export const useT = (): Translate => useI18n().t
