export type PigpenStyle = 'grid' | 'crosses'

export type PigpenShape =
  | { kind: 'cell'; row: number; col: number; dots: number }
  | { kind: 'wedge'; side: 'top' | 'left' | 'right' | 'bottom'; dots: number }

/** Where a letter sits in the pigpen figure, by its place in the alphabet. */
export function pigpenShape(index: number, style: PigpenStyle): PigpenShape {
  if (style === 'crosses' && index >= 18) {
    const j = index - 18
    return { kind: 'wedge', side: (['top', 'left', 'right', 'bottom'] as const)[j % 4], dots: j >= 4 ? 1 : 0 }
  }
  return { kind: 'cell', row: Math.floor((index % 9) / 3), col: index % 3, dots: Math.floor(index / 9) }
}

const STROKE = { stroke: '#000', strokeWidth: 1.6, strokeLinecap: 'round', fill: 'none' } as const

/** A braille cell: two columns of three dots, numbered 1 to 3 down the left and 4 to 6 down the right. Raised dots are black. */
export function BrailleGlyph({ dots, className = 'h-9' }: { dots: string; className?: string }) {
  return (
    <svg viewBox="0 0 14 22" className={className} role="img" aria-label={`braille ${dots}`}>
      {[1, 2, 3, 4, 5, 6].map((n) => {
        const x = n <= 3 ? 4 : 10
        const y = 3.5 + ((n - 1) % 3) * 7.5
        return dots.includes(String(n))
          ? <circle key={n} cx={x} cy={y} r={2.6} fill="#000" />
          : <circle key={n} cx={x} cy={y} r={1} fill="#bbb" />
      })}
    </svg>
  )
}

/**
 * One pigpen symbol: the lines around the letter's cell of a 3 x 3 grid (on the sides that touch another cell), or the
 * two lines that frame a wedge of a cross, with a dot for the second grid and cross.
 */
export function PigpenGlyph({ index, style, className = 'h-9' }: { index: number; style: PigpenStyle; className?: string }) {
  const shape = pigpenShape(index, style)
  const dots = shape.dots
  return (
    <svg viewBox="0 0 24 24" className={className} role="img" aria-label={`pigpen ${index + 1}`}>
      {shape.kind === 'cell'
        ? (
            <g {...STROKE}>
              {shape.col > 0 && <line x1="4" y1="4" x2="4" y2="20" />}
              {shape.col < 2 && <line x1="20" y1="4" x2="20" y2="20" />}
              {shape.row > 0 && <line x1="4" y1="4" x2="20" y2="4" />}
              {shape.row < 2 && <line x1="4" y1="20" x2="20" y2="20" />}
            </g>
          )
        : (
            <g {...STROKE}>
              {shape.side === 'top' && <polyline points="4,4 12,12 20,4" />}
              {shape.side === 'bottom' && <polyline points="4,20 12,12 20,20" />}
              {shape.side === 'left' && <polyline points="4,4 12,12 4,20" />}
              {shape.side === 'right' && <polyline points="20,4 12,12 20,20" />}
            </g>
          )}
      {Array.from({ length: dots }, (_, i) => <circle key={i} cx={dots === 1 ? 12 : 9 + i * 6} cy="12" r="1.8" fill="#000" />)}
    </svg>
  )
}

/** The shapes of the digits 1 to 9 in the top right quarter: each is a list of line segments in a 1 x 1 cell (x from the stem, y from the outer end). */
const UNIT_LINES: Record<number, [number, number, number, number][]> = {
  1: [[0, 0, 1, 0]],
  2: [[0, 1, 1, 1]],
  3: [[0, 0, 1, 1]],
  4: [[0, 1, 1, 0]],
  5: [[0, 1, 1, 0], [0, 0, 1, 0]],
  6: [[1, 0, 1, 1]],
  7: [[0, 0, 1, 0], [1, 0, 1, 1]],
  8: [[0, 1, 1, 1], [1, 0, 1, 1]],
  9: [[0, 0, 1, 0], [0, 1, 1, 1], [1, 0, 1, 1]],
}

/**
 * A Cistercian numeral: a vertical stem with the units top right, tens top left, hundreds bottom right and thousands
 * bottom left. The left side and the bottom are the mirror image of the top right.
 */
export function CistercianGlyph({ digits, className = 'h-14' }: { digits: [number, number, number, number]; className?: string }) {
  const [units, tens, hundreds, thousands] = digits
  const cell = 8
  const top = 3
  const bottom = top + cell * 3
  const x0 = 12
  const quarter = (digit: number, mirrorX: boolean, mirrorY: boolean) =>
    (UNIT_LINES[digit] ?? []).map(([ax, ay, bx, by], i) => {
      const px = (u: number) => x0 + (mirrorX ? -u : u) * cell
      const py = (v: number) => (mirrorY ? bottom - v * cell : top + v * cell)
      return <line key={`${digit}${i}`} x1={px(ax)} y1={py(ay)} x2={px(bx)} y2={py(by)} />
    })
  return (
    <svg viewBox={`0 0 24 ${bottom + top}`} className={className} role="img" aria-label={`cistercian ${thousands}${hundreds}${tens}${units}`}>
      <g {...STROKE}>
        <line x1={x0} y1={top} x2={x0} y2={bottom} />
        {quarter(units, false, false)}
        {quarter(tens, true, false)}
        {quarter(hundreds, false, true)}
        {quarter(thousands, true, true)}
      </g>
    </svg>
  )
}

/** A Morse code as dots and dashes drawn as shapes, so it reads the same in every font. */
export function MorseGlyph({ code, className = 'h-3' }: { code: string; className?: string }) {
  let x = 1
  const marks = [...code].map((c, i) => {
    const mark = c === '-' ? <rect key={i} x={x} y={1} width={7} height={3} rx={1.5} /> : <circle key={i} cx={x + 1.5} cy={2.5} r={1.5} />
    x += c === '-' ? 9 : 5
    return mark
  })
  return <svg viewBox={`0 0 ${x} 5`} className={className} style={{ width: `${x * 0.2}em` }} role="img" aria-label={code} fill="#000">{marks}</svg>
}
