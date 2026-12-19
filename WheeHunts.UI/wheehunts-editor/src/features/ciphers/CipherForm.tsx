import { Button, Select, TextArea, TextInput } from '../../components/ui'
import { useT, type MessageKey } from '../../i18n/I18n'
import { CipherHandout } from './CipherSheet'
import { unsupported } from './encode'
import {
  BRAILLE_STANDARD, CIPHERS, cipherConfig, defaultAlphabet, MORSE_STANDARD, readCipher, shiftedAlphabet,
  type CipherConfig, type CipherKind,
} from './tables'

type Config = Record<string, unknown>

/** Keep only what a code can hold: braille dot numbers 1 to 6, once each in order; Morse dots and dashes. */
const clean = (cipher: CipherKind, value: string) =>
  cipher === 'braille' ? [...new Set(value.replace(/[^1-6]/g, ''))].sort().join('') : value.replace(/[^.-]/g, '').slice(0, 8)

/** The form of a `cipher` handout: the code, the message, what to print, and the settings the code has. */
export function CipherForm({ config, onChange, language }: { config: Config; onChange: (config: Config) => void; language: string }) {
  const t = useT()
  const c = readCipher(config)
  const set = (next: Partial<CipherConfig>) => onChange(cipherConfig({ ...c, ...next }))
  const named = (key: string) => t(key as MessageKey)
  const usesAlphabet = c.cipher !== 'ascii' && c.cipher !== 'cistercian'
  const letterTable = c.cipher === 'braille' || c.cipher === 'morse'
  const standard = c.cipher === 'braille' ? BRAILLE_STANDARD : MORSE_STANDARD
  const bad = unsupported(c)
  const shifted = shiftedAlphabet(c.alphabet, c.keyword, c.shift)

  const chooseCipher = (next: CipherKind) => {
    // A new code starts with the letters its tradition uses, unless the author has changed them.
    const wasDefault = c.alphabet === defaultAlphabet(c.cipher, language, c.style)
    set({ cipher: next, alphabet: wasDefault || c.alphabet === '' ? defaultAlphabet(next, language, c.style) : c.alphabet, table: {} })
  }

  return (
    <div className="flex flex-col gap-3">
      <Select label={t('cipher.cipher')} value={c.cipher} onChange={(e) => chooseCipher(e.target.value as CipherKind)}>
        {CIPHERS.map((k) => <option key={k} value={k}>{named(`cipher.type.${k}`)}</option>)}
      </Select>

      <TextArea
        label={c.cipher === 'cistercian' ? t('cipher.message.numbers') : t('cipher.message')}
        hint={t('cipher.message.hint')}
        rows={3}
        maxLength={400}
        value={c.message}
        onChange={(e) => set({ message: e.target.value })}
      />
      {bad.length > 0 && <p role="alert" className="text-xs text-red-700">{t('cipher.message.unsupported', { chars: bad.join(' ') })}</p>}

      {usesAlphabet && (
        <div className="flex flex-col gap-1">
          <TextInput label={t('cipher.alphabet')} hint={t('cipher.alphabet.hint')} value={c.alphabet} maxLength={40} onChange={(e) => set({ alphabet: [...new Set(e.target.value.toLowerCase().replace(/[^\p{L}]/gu, ''))].join('') })} />
          <Button className="self-start" onClick={() => set({ alphabet: defaultAlphabet(c.cipher, language, c.style) })}>{t('cipher.alphabet.reset')}</Button>
        </div>
      )}

      {c.cipher === 'shift' && (
        <>
          <TextInput label={t('cipher.keyword')} hint={t('cipher.keyword.hint')} value={c.keyword} onChange={(e) => set({ keyword: [...new Set(e.target.value.toLowerCase())].filter((ch) => c.alphabet.includes(ch)).join('') })} />
          <TextInput label={t('cipher.shift')} type="number" min={0} max={Math.max(0, c.alphabet.length - 1)} value={c.shift} onChange={(e) => set({ shift: Math.max(0, Math.min(Math.max(0, c.alphabet.length - 1), Math.floor(Number(e.target.value) || 0))) })} />
          <p className="font-mono text-xs break-all text-slate-600" data-testid="cipher-alphabet">{c.alphabet.toUpperCase()}<br />{shifted.toUpperCase()}</p>
        </>
      )}

      {c.cipher === 'ascii' && (
        <Select label={t('cipher.base')} value={c.base} onChange={(e) => set({ base: e.target.value as CipherConfig['base'] })}>
          {(['decimal', 'hex', 'binary'] as const).map((b) => <option key={b} value={b}>{named(`cipher.base.${b}`)}</option>)}
        </Select>
      )}

      {c.cipher === 'pigpen' && (
        <Select
          label={t('cipher.style')}
          value={c.style}
          onChange={(e) => {
            const style = e.target.value as CipherConfig['style']
            const wasDefault = c.alphabet === defaultAlphabet('pigpen', language, c.style)
            set({ style, alphabet: wasDefault ? defaultAlphabet('pigpen', language, style) : c.alphabet })
          }}
        >
          {(['grid', 'crosses'] as const).map((s) => <option key={s} value={s}>{named(`cipher.style.${s}`)}</option>)}
        </Select>
      )}

      {letterTable && (
        <details className="rounded-md border border-slate-200 p-2">
          <summary className="cursor-pointer text-sm font-medium text-slate-700">{t('cipher.table')}</summary>
          <p className="my-2 text-xs text-slate-500">{c.cipher === 'braille' ? t('cipher.table.braille') : t('cipher.table.morse')}</p>
          <div className="grid grid-cols-3 gap-2">
            {[...c.alphabet].map((letter) => (
              <label key={letter} className="flex items-center gap-1 text-sm">
                <b className="w-5 font-mono">{letter.toUpperCase()}</b>
                <input
                  className="w-full rounded border border-slate-300 px-1 py-0.5 font-mono text-sm"
                  aria-label={letter.toUpperCase()}
                  placeholder={standard[letter] ?? ''}
                  value={c.table[letter] ?? ''}
                  onChange={(e) => {
                    const value = clean(c.cipher, e.target.value)
                    const table = { ...c.table }
                    if (value === '') delete table[letter]
                    else table[letter] = value
                    set({ table })
                  }}
                />
              </label>
            ))}
          </div>
        </details>
      )}

      <fieldset className="flex flex-col gap-1">
        <legend className="text-sm font-medium text-slate-700">{t('cipher.print')}</legend>
        <label className="flex items-center gap-2 text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4" checked={c.showMessage} onChange={(e) => set({ showMessage: e.target.checked })} />
          {t('cipher.print.message')}
        </label>
        <label className="flex items-center gap-2 text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4" checked={c.showKey} onChange={(e) => set({ showKey: e.target.checked })} />
          {t('cipher.print.key')}
        </label>
      </fieldset>

      <div className="max-h-72 overflow-auto rounded-md border border-slate-200 bg-white p-2" aria-label={t('cipher.preview')}>
        <CipherHandout config={config} />
      </div>
    </div>
  )
}
