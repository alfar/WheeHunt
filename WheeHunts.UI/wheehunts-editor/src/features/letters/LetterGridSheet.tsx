import { useT } from '../../i18n/I18n'
import { readLetterGrid } from './model'

const frame = (columns: number) => ({ gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))` })

/** The sheet of letters. */
export function LetterGridSheet({ config, className = '' }: { config: Record<string, unknown>; className?: string }) {
  const g = readLetterGrid(config)
  return (
    <div className={`grid w-full max-w-[120mm] break-inside-avoid border-2 border-slate-800 ${className}`} style={frame(g.columns)} role="table" aria-label="letters">
      {[...g.letters].map((letter, i) => (
        <div key={i} role="cell" className="flex aspect-square items-center justify-center border border-slate-400 text-[6mm] font-bold">{letter}</div>
      ))}
    </div>
  )
}

/**
 * The mask, the same size as the letters. A cut-out mask is dark with a hole to cut at each letter of the word; a marked
 * mask is for a transparent sheet and only has those squares marked. Either way it spells the word laid over the letters.
 */
export function LetterMaskSheet({ config, className = '' }: { config: Record<string, unknown>; className?: string }) {
  const g = readLetterGrid(config)
  const holes = new Set(g.positions)
  const cutout = g.mask === 'cutout'
  return (
    <div className={`grid w-full max-w-[120mm] break-inside-avoid border-2 border-slate-800 ${className}`} style={frame(g.columns)} role="table" aria-label="mask">
      {[...g.letters].map((_, i) => (
        <div
          key={i}
          role="cell"
          className={`aspect-square border border-slate-400 ${holes.has(i) ? (cutout ? 'border-2 border-dashed border-slate-900 bg-white' : 'border-2 border-slate-900') : cutout ? 'bg-slate-700' : ''}`}
        />
      ))}
    </div>
  )
}

/** The pair of sheets: the letters, then the mask with a line telling what to do with it. */
export function LetterGridHandout({ config }: { config: Record<string, unknown> }) {
  const t = useT()
  const g = readLetterGrid(config)
  return (
    <div className="flex flex-col gap-3">
      <LetterGridSheet config={config} />
      <div className="break-before-page flex flex-col gap-2">
        <LetterMaskSheet config={config} />
        <p className="text-sm">{t(g.mask === 'cutout' ? 'letters.mask.cutout.how' : 'letters.mask.marked.how')}</p>
      </div>
    </div>
  )
}
