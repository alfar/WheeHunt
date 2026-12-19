import { useState } from 'react'
import { Button, Select, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { MediaReferenceField } from '../blocks/MediaReferenceField'
import { CoordinateGridSheet } from './CoordinateGridSheet'
import { columnLetters, gridConfig, MAX_SIZE, MAX_TEXT, parseChain, readGrid, squareName, type GridCell } from './model'

type Config = Record<string, unknown>

/**
 * The form of a `coordinate-grid` handout: the size, the squares (click one to give it a text or a picture), and an
 * optional chain, the order in which one hint leads to the next.
 */
export function CoordinateGridForm({ config, onChange }: { config: Config; onChange: (config: Config) => void }) {
  const t = useT()
  const grid = readGrid(config)
  const [selected, setSelected] = useState<string | null>(null)
  const [chainText, setChainText] = useState(grid.chain.join(' '))
  const set = (patch: Partial<typeof grid>) => onChange(gridConfig({ ...grid, ...patch }))
  const cell: GridCell = (selected && grid.cells[selected]) || {}
  const sizes = Array.from({ length: MAX_SIZE }, (_, i) => i + 1)

  const setCell = (next: GridCell) => {
    if (!selected) return
    const cells = { ...grid.cells }
    if (next.text || next.image) cells[selected] = next
    else delete cells[selected]
    set({ cells })
  }
  const setChain = (chain: string[]) => { setChainText(chain.join(' ')); set({ chain }) }
  const resize = (patch: { columns?: number; rows?: number }) => {
    setSelected(null)
    const next = { ...grid, ...patch }
    setChainText(parseChain(chainText, next.columns, next.rows).join(' '))
    onChange(gridConfig(next))
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="grid grid-cols-2 gap-2">
        <Select label={t('grid.columns')} value={String(grid.columns)} onChange={(e) => resize({ columns: Number(e.target.value) })}>
          {sizes.map((n) => <option key={n} value={n}>{n} (A–{String.fromCharCode(64 + n)})</option>)}
        </Select>
        <Select label={t('grid.rows')} value={String(grid.rows)} onChange={(e) => resize({ rows: Number(e.target.value) })}>
          {sizes.map((n) => <option key={n} value={n}>{n}</option>)}
        </Select>
      </div>

      <div role="group" aria-label={t('grid.squares')} className="grid gap-0.5" style={{ gridTemplateColumns: `repeat(${grid.columns}, minmax(0, 1fr))` }}>
        {Array.from({ length: grid.rows }, (_, row) => columnLetters(grid.columns).map((_letter, column) => {
          const square = squareName(column, row)
          const filled = !!(grid.cells[square]?.text || grid.cells[square]?.image)
          const order = grid.chain.indexOf(square)
          return (
            <button
              key={square}
              type="button"
              aria-label={square}
              aria-pressed={selected === square}
              onClick={() => setSelected(square)}
              className={`relative aspect-square rounded border text-[10px] ${selected === square ? 'border-sky-600 ring-2 ring-sky-300' : 'border-slate-300'} ${filled ? 'bg-teal-100 font-semibold' : 'bg-white text-slate-400'}`}
            >
              {square}
              {order >= 0 && <span className="absolute top-0 right-0 rounded-bl bg-slate-800 px-0.5 text-[8px] text-white">{order + 1}</span>}
            </button>
          )
        }))}
      </div>

      {selected
        ? (
            <fieldset className="flex flex-col gap-2 rounded-md border border-slate-200 p-3">
              <legend className="px-1 text-sm font-medium text-slate-700">{t('grid.cell', { square: selected })}</legend>
              <TextInput
                label={t('grid.cell.text')}
                maxLength={MAX_TEXT}
                value={cell.text ?? ''}
                onChange={(e) => setCell({ ...cell, text: e.target.value === '' ? undefined : e.target.value })}
              />
              <MediaReferenceField
                label={t('grid.cell.image')}
                optional
                value={cell.image}
                onChange={(image) => setCell({ ...cell, image })}
              />
              {grid.chain.includes(selected)
                ? <Button onClick={() => setChain(grid.chain.filter((s) => s !== selected))}>{t('grid.chain.remove', { square: selected })}</Button>
                : <Button onClick={() => setChain([...grid.chain, selected])}>{t('grid.chain.add', { square: selected })}</Button>}
            </fieldset>
          )
        : <p className="text-xs text-slate-500">{t('grid.pick')}</p>}

      <TextInput
        label={t('grid.chain')}
        hint={t('grid.chain.hint')}
        value={chainText}
        onChange={(e) => { setChainText(e.target.value); set({ chain: parseChain(e.target.value, grid.columns, grid.rows) }) }}
      />

      <div className="max-h-96 overflow-auto rounded-md border border-slate-200 bg-white p-2" aria-label={t('grid.preview')}>
        <CoordinateGridSheet config={gridConfig(grid)} />
      </div>
    </div>
  )
}
