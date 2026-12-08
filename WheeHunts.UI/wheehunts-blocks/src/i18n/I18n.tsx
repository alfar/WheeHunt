import { createContext, useContext, useMemo, type ReactNode } from 'react'
import { da } from './da'
import { en } from './en'

export type Locale = 'da' | 'en'
export type MessageKey = keyof typeof da
export type Translate = (key: MessageKey, params?: Record<string, string | number>) => string

const catalogues: Record<Locale, Record<MessageKey, string>> = { da, en }

/** Danish unless the browser is set to English. */
export function detectLocale(): Locale {
  return typeof navigator !== 'undefined' && navigator.language.toLowerCase().startsWith('en') ? 'en' : 'da'
}

const translator = (locale: Locale): Translate => (key, params) => {
  const text = catalogues[locale][key] ?? key
  return params ? text.replace(/\{(\w+)\}/g, (_, name: string) => String(params[name] ?? `{${name}}`)) : text
}

const BlocksI18nContext = createContext<Translate>(translator('da'))

/** The blocks' own words, in a language. An app wraps the blocks in this; without it they speak Danish. */
export function BlocksI18nProvider({ children, locale }: { children: ReactNode; locale: Locale }) {
  const t = useMemo(() => translator(locale), [locale])
  return <BlocksI18nContext.Provider value={t}>{children}</BlocksI18nContext.Provider>
}

export const useT = (): Translate => useContext(BlocksI18nContext)
