import { Select } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import type { PlanRefs } from '../rules/refs'

type Config = Record<string, unknown>

/** The ways a code can be cut: pieces, with the columns and rows they make (the same as the printed sheet). */
export const PIECE_CUTS = [
  { pieces: 4, columns: 2, rows: 2 },
  { pieces: 6, columns: 3, rows: 2 },
  { pieces: 9, columns: 3, rows: 3 },
] as const

/** The form of a `qr-pieces` handout: which scene's code, how many pieces, and which of them this block hands out. */
export function QrPiecesForm({ config, onChange, refs }: { config: Config; onChange: (config: Config) => void; refs: PlanRefs }) {
  const t = useT()
  const scene = typeof config.scene === 'string' ? config.scene : ''
  const pieces = typeof config.pieces === 'number' ? config.pieces : 4
  const parts = Array.isArray(config.parts) ? (config.parts as number[]) : []

  const setPieces = (next: number) => onChange({ ...config, pieces: next, parts: parts.filter((p) => p <= next) })
  const toggle = (part: number) =>
    onChange({ ...config, parts: parts.includes(part) ? parts.filter((p) => p !== part) : [...parts, part].sort((a, b) => a - b) })

  return (
    <div className="flex flex-col gap-3">
      <Select label={t('qrpieces.scene')} value={scene} onChange={(e) => onChange({ ...config, scene: e.target.value })}>
        <option value="">{t('merge.choose')}</option>
        {refs.scenes.map((s) => <option key={s.id} value={s.id}>{s.title || t('common.untitled')}</option>)}
      </Select>
      <Select label={t('qrpieces.pieces')} value={String(pieces)} onChange={(e) => setPieces(Number(e.target.value))}>
        {PIECE_CUTS.map((c) => <option key={c.pieces} value={c.pieces}>{t('qrpieces.pieces.option', { n: c.pieces, columns: c.columns, rows: c.rows })}</option>)}
      </Select>
      <fieldset className="flex flex-col gap-2">
        <legend className="text-sm font-medium text-slate-700">{t('qrpieces.parts')}</legend>
        <div className="grid grid-cols-3 gap-2">
          {Array.from({ length: pieces }, (_, i) => i + 1).map((n) => (
            <label key={n} className="flex items-center gap-2 text-sm text-slate-700">
              <input type="checkbox" className="h-4 w-4" checked={parts.includes(n)} onChange={() => toggle(n)} />
              {t('qrpieces.part', { n })}
            </label>
          ))}
        </div>
        <p className="text-xs text-slate-500">{t('qrpieces.help')}</p>
      </fieldset>
    </div>
  )
}
