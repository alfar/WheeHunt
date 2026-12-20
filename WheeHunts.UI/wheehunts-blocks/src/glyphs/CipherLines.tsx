import { BrailleGlyph, CistercianGlyph, MorseGlyph, PigpenGlyph, type PigpenStyle } from './Glyphs'

/** One written sign of an encoded message, as the server sends it to a phone. It never says which letter it stands for. */
export type CipherSign =
  | { kind: 'text'; text: string }
  | { kind: 'braille'; dots: string }
  | { kind: 'morse'; code: string }
  | { kind: 'pigpen'; index: number }
  | { kind: 'cistercian'; digits: [number, number, number, number] }

/** A message as lines of words of signs. */
export type CipherLinesData = CipherSign[][][]

function Sign({ sign }: { sign: CipherSign }) {
  switch (sign.kind) {
    case 'braille': return <BrailleGlyph dots={sign.dots} />
    case 'morse': return <span className="inline-flex items-center" aria-label={sign.code}><MorseGlyph code={sign.code} className="h-4" /></span>
    case 'pigpen': return null
    case 'cistercian': return <CistercianGlyph digits={sign.digits} />
    default: return <span>{sign.text}</span>
  }
}

/**
 * The encoded message: words separated by wide gaps, lines kept. Letter substitutions (the shift cipher) are set close together,
 * numbers and glyphs apart. The printed sheet and the phone draw it with this one component.
 */
export function CipherLines({ lines, cipher, style = 'grid' }: { lines: CipherLinesData; cipher: string; style?: PigpenStyle }) {
  const compact = cipher === 'shift'
  return (
    <div className="flex flex-col gap-3">
      {lines.map((line, l) => (
        <div key={l} className="flex flex-wrap items-end gap-x-7 gap-y-3">
          {line.map((word, w) => (
            compact
              ? <span key={w} className="font-mono text-2xl font-semibold tracking-[0.18em]">{word.map((s) => (s.kind === 'text' ? s.text : '')).join('')}</span>
              : (
                  <span key={w} className="inline-flex flex-wrap items-end gap-x-2 gap-y-1 font-mono text-xl">
                    {word.map((s, i) => (s.kind === 'pigpen' ? <PigpenGlyph key={i} index={s.index} style={style} className="h-10" /> : <Sign key={i} sign={s} />))}
                  </span>
                )
          ))}
        </div>
      ))}
    </div>
  )
}
