import { Button, Select, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { LetterGridSheet, LetterMaskSheet } from './LetterGridSheet'
import { cleanWord, letterGridConfig, makeGrid, MAX_SIZE, readLetterGrid, type MaskKind } from './model'

type Config = Record<string, unknown>

/**
 * The form of a `letter-grid` handout: the word, the size, the kind of mask, and a button for a new throw of the filler
 * letters. The grid is made here and stored, so the printed sheet is what was previewed.
 */
export function LetterGridForm({ config, onChange, language }: { config: Config; onChange: (config: Config) => void; language: string }) {
  const t = useT()
  const g = readLetterGrid(config)
  const sizes = Array.from({ length: MAX_SIZE }, (_, i) => i + 1)
  const make = (patch: { word?: string; columns?: number; rows?: number; mask?: MaskKind }) => {
    const next = { word: g.word, columns: g.columns, rows: g.rows, mask: g.mask, ...patch }
    onChange(letterGridConfig(makeGrid(next.word, next.columns, next.rows, next.mask, language)))
  }
  const size = g.columns * g.rows

  return (
    <div className="flex flex-col gap-3">
      <TextInput
        label={t('letters.word')}
        hint={t('letters.word.hint')}
        maxLength={size}
        value={g.word}
        onChange={(e) => make({ word: cleanWord(e.target.value) })}
      />
      <div className="grid grid-cols-3 gap-2">
        <Select label={t('grid.columns')} value={String(g.columns)} onChange={(e) => make({ columns: Number(e.target.value) })}>
          {sizes.map((n) => <option key={n} value={n}>{n}</option>)}
        </Select>
        <Select label={t('grid.rows')} value={String(g.rows)} onChange={(e) => make({ rows: Number(e.target.value) })}>
          {sizes.map((n) => <option key={n} value={n}>{n}</option>)}
        </Select>
        <Select label={t('letters.mask')} value={g.mask} onChange={(e) => make({ mask: e.target.value as MaskKind })}>
          <option value="cutout">{t('letters.mask.cutout')}</option>
          <option value="marked">{t('letters.mask.marked')}</option>
        </Select>
      </div>
      <Button className="self-start" onClick={() => make({})}>{t('letters.reshuffle')}</Button>

      <div className="grid max-h-96 grid-cols-2 gap-2 overflow-auto rounded-md border border-slate-200 bg-white p-2" aria-label={t('grid.preview')}>
        <LetterGridSheet config={config} />
        <LetterMaskSheet config={config} />
      </div>
    </div>
  )
}
