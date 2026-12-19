import type { ReactNode } from 'react'
import { useT, type MessageKey } from '../../i18n/I18n'
import { encodeMessage, type Written } from './encode'
import { BrailleGlyph, CistercianGlyph, MorseGlyph, PigpenGlyph } from './Glyphs'
import {
  asciiCode, brailleDigit, brailleOf, BRAILLE_NUMBER_SIGN, DIGITS, morseOf, MORSE_CH, MORSE_SIGNS, pigpenFigures, PRINTABLE,
  readCipher, shiftedAlphabet, type CipherConfig,
} from './tables'

const upper = (s: string) => s.toLocaleUpperCase()

function Sign({ w }: { w: Written }) {
  switch (w.kind) {
    case 'braille': return <BrailleGlyph dots={w.dots} />
    case 'morse': return <span className="inline-flex items-center" aria-label={w.code}><MorseGlyph code={w.code} className="h-4" /></span>
    case 'pigpen': return null
    case 'cistercian': return <CistercianGlyph digits={w.digits} />
    default: return <span>{w.text}</span>
  }
}

/** The encoded message: words separated by wide gaps, lines kept. Letter substitutions are set close together, numbers and glyphs apart. */
export function CipherMessage({ config }: { config: CipherConfig }) {
  const encoded = encodeMessage(config)
  const compact = config.cipher === 'shift'
  return (
    <div className="flex flex-col gap-3">
      {encoded.map((line, l) => (
        <div key={l} className="flex flex-wrap items-end gap-x-7 gap-y-3">
          {line.map((word, w) => (
            compact
              ? <span key={w} className="font-mono text-2xl font-semibold tracking-[0.18em]">{word.map((s) => (s.kind === 'text' ? s.text : '')).join('')}</span>
              : (
                  <span key={w} className="inline-flex flex-wrap items-end gap-x-2 gap-y-1 font-mono text-xl">
                    {word.map((s, i) => (s.kind === 'pigpen' ? <PigpenGlyph key={i} index={s.index} style={config.style} className="h-10" /> : <Sign key={i} w={s} />))}
                  </span>
                )
          ))}
        </div>
      ))}
    </div>
  )
}

function Chart({ title, children }: { title?: string; children: ReactNode }) {
  return (
    <div className="break-inside-avoid">
      {title && <h3 className="mb-1 text-sm font-semibold">{title}</h3>}
      {children}
    </div>
  )
}

/** The Morse decoding tree: start at the top, take the light field for a dot and the dark one for a dash, and read the letter where the signals end. */
function MorseTree({ config }: { config: CipherConfig }) {
  const entries: [string, string][] = [...config.alphabet].flatMap((c) => { const code = morseOf(c, config.table); return code ? [[c, code] as [string, string]] : [] })
  if (/[æøå]/.test(config.alphabet)) entries.push([MORSE_CH[0], config.table[MORSE_CH[0]] ?? MORSE_CH[1]])
  // The tree stops at four signals, as on spejderliv.dk; longer codes (such as Å) are in the table only.
  const levels = Math.min(4, Math.max(1, ...entries.map(([, code]) => code.length)))
  return (
    <div className="flex flex-col gap-px text-center text-sm font-semibold" role="img" aria-label="Morse tree">
      {Array.from({ length: levels }, (_, i) => i + 1).map((level) => (
        <div key={level} className="flex gap-px">
          {Array.from({ length: 2 ** level }, (_, cell) => {
            const code = cell.toString(2).padStart(level, '0').replaceAll('0', '.').replaceAll('1', '-')
            const letters = entries.filter(([, c]) => c === code).map(([c]) => upper(c))
            return <div key={cell} className={`min-h-6 flex-1 border border-slate-700 py-0.5 ${cell % 2 === 0 ? 'bg-white' : 'bg-slate-300'}`}>{letters.join(' ')}</div>
          })}
        </div>
      ))}
    </div>
  )
}

function KeyGrid({ children, columns = 7 }: { children: ReactNode; columns?: number }) {
  return <div className="grid gap-x-4 gap-y-2" style={{ gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))` }}>{children}</div>
}

function PigpenKey({ config }: { config: CipherConfig }) {
  const letters = [...config.alphabet]
  return (
    <div className="flex flex-wrap items-end gap-x-8 gap-y-4">
      {pigpenFigures(letters.length, config.style).map((fig) => (
        <div key={`${fig.kind}${fig.first}`} className="flex flex-col items-center gap-1">
          <div className="h-3 text-lg leading-none">{'•'.repeat(fig.dots)}</div>
          {fig.kind === 'grid'
            ? (
                <div className="grid grid-cols-3 border-slate-900 text-center text-lg">
                  {Array.from({ length: 9 }, (_, i) => (
                    <div key={i} className={`flex size-9 items-center justify-center border-slate-900 ${i % 3 < 2 ? 'border-r-[1.5px]' : ''} ${i < 6 ? 'border-b-[1.5px]' : ''}`}>
                      {i < fig.count ? upper(letters[fig.first + i]) : ''}
                    </div>
                  ))}
                </div>
              )
            : (
                <svg viewBox="0 0 80 80" className="size-24" role="img" aria-label="pigpen cross">
                  <path d="M2 2 L78 78 M78 2 L2 78" stroke="#000" strokeWidth="1.5" />
                  {(['top', 'left', 'right', 'bottom'] as const).slice(0, fig.count).map((side, i) => {
                    const [x, y] = { top: [40, 18], left: [14, 44], right: [66, 44], bottom: [40, 70] }[side]
                    return <text key={side} x={x} y={y} textAnchor="middle" fontSize="16" fontFamily="sans-serif">{upper(letters[fig.first + i])}</text>
                  })}
                </svg>
              )}
        </div>
      ))}
    </div>
  )
}

/** The key chart the children decode with. */
export function CipherKey({ config }: { config: CipherConfig }) {
  const t = useT()
  const letters = [...config.alphabet]
  const named = (key: string) => t(key as MessageKey)
  const title = named(`cipher.type.${config.cipher}`)
  switch (config.cipher) {
    case 'a1z26':
      return (
        <Chart title={title}>
          <KeyGrid columns={10}>{letters.map((c, i) => <div key={c} className="font-mono"><b>{upper(c)}</b> {i + 1}</div>)}</KeyGrid>
        </Chart>
      )
    case 'shift': {
      const cipher = [...shiftedAlphabet(config.alphabet, config.keyword, config.shift)]
      return (
        <Chart title={title}>
          <div className="flex flex-wrap font-mono text-lg">
            {letters.map((c, i) => (
              <div key={c} className="flex w-9 flex-col items-center border border-slate-700">
                <span className="font-semibold">{upper(cipher[i])}</span>
                <span className="w-full border-t border-slate-700 text-center text-slate-600">{upper(c)}</span>
              </div>
            ))}
          </div>
          <p className="mt-1 text-xs text-slate-600">{t('cipher.key.shiftHelp')}</p>
        </Chart>
      )
    }
    case 'braille':
      return (
        <Chart title={title}>
          <KeyGrid columns={9}>
            {letters.flatMap((c) => { const dots = brailleOf(c, config.table); return dots ? [<div key={c} className="flex items-end gap-1"><BrailleGlyph dots={dots} className="h-8" /><b>{upper(c)}</b></div>] : [] })}
          </KeyGrid>
          <div className="mt-2 flex flex-wrap items-end gap-3">
            <div className="flex items-end gap-1"><BrailleGlyph dots={BRAILLE_NUMBER_SIGN} className="h-8" /><span className="text-sm">{t('cipher.key.numberSign')}</span></div>
            {[...DIGITS.slice(1), '0'].map((d) => <div key={d} className="flex items-end gap-1"><BrailleGlyph dots={brailleDigit(d)} className="h-8" /><b>{d}</b></div>)}
          </div>
        </Chart>
      )
    case 'morse': {
      const rows: [string, string][] = [
        ...letters.flatMap((c) => { const code = morseOf(c, config.table); return code ? [[upper(c), code] as [string, string]] : [] }),
        ...(/[æøå]/.test(config.alphabet) ? [[upper(MORSE_CH[0]), config.table[MORSE_CH[0]] ?? MORSE_CH[1]] as [string, string]] : []),
        ...[...DIGITS.slice(1), '0'].map((d) => [d, morseOf(d, config.table)] as [string, string]),
        ...MORSE_SIGNS,
      ]
      return (
        <div className="flex flex-col gap-4">
          <Chart title={title}>
            <KeyGrid columns={6}>{rows.map(([c, code]) => <div key={c} className="flex items-center gap-2 text-lg"><b className="w-7 font-mono">{c}</b><MorseGlyph code={code} className="h-3.5" /></div>)}</KeyGrid>
          </Chart>
          <Chart title={t('cipher.key.morseTree')}>
            <MorseTree config={config} />
            <p className="mt-1 text-xs text-slate-600">{t('cipher.key.morseTreeHelp')}</p>
          </Chart>
        </div>
      )
    }
    case 'ascii':
      return (
        <Chart title={`${title} (${t(`cipher.base.${config.base}` as MessageKey)})`}>
          <KeyGrid columns={8}>
            {PRINTABLE.map((c) => <div key={c} className="font-mono text-sm"><b>{c === ' ' ? '␣' : c}</b> {asciiCode(c, config.base)}</div>)}
          </KeyGrid>
        </Chart>
      )
    case 'pigpen':
      return <Chart title={title}><PigpenKey config={config} /></Chart>
    case 'cistercian':
      return (
        <Chart title={title}>
          <div className="flex flex-wrap items-end gap-3">
            {Array.from({ length: 9 }, (_, i) => i + 1).map((n) => (
              <div key={n} className="flex flex-col items-center"><CistercianGlyph digits={[n, 0, 0, 0]} className="h-12" /><b>{n}</b></div>
            ))}
          </div>
          <div className="mt-2 flex flex-wrap items-end gap-3">
            {([[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]] as [number, number, number, number][]).map((d, i) => (
              <div key={i} className="flex flex-col items-center"><CistercianGlyph digits={d} className="h-12" /><b>{10 ** i}</b></div>
            ))}
          </div>
          <p className="mt-1 text-xs text-slate-600">{t('cipher.key.cistercianHelp')}</p>
        </Chart>
      )
  }
}

/** What one `cipher` handout block prints: the message, the key chart, or both, as the block says. */
export function CipherHandout({ config: raw }: { config: Record<string, unknown> }) {
  const config = readCipher(raw)
  if (config.message.trim() === '' && config.showMessage && !config.showKey) return null
  return (
    <div className="flex flex-col gap-4">
      {config.showMessage && config.message.trim() !== '' && <CipherMessage config={config} />}
      {config.showKey && <CipherKey config={config} />}
    </div>
  )
}
