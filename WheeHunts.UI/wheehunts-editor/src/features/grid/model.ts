import type { MediaReference } from '../../api/types'

/** The most columns (A to J) and rows, as on the server (CoordinateGrid.MaxSize). A hint has to be readable, so the grid stays small. */
export const MAX_SIZE = 10
export const MAX_TEXT = 60

export interface GridCell { text?: string; image?: MediaReference }

export interface GridConfig {
  columns: number
  rows: number
  cells: Record<string, GridCell>
  chain: string[]
}

/** The name of a square: the column letter and the row number, as in a game of battleships (A1 is top left). */
export const squareName = (column: number, row: number) => `${String.fromCharCode(65 + column)}${row + 1}`

export const columnLetters = (columns: number) => Array.from({ length: columns }, (_, i) => String.fromCharCode(65 + i))

const isSquare = (s: unknown, columns: number, rows: number): s is string => {
  const m = typeof s === 'string' ? /^([A-J])([1-9]|10)$/.exec(s) : null
  return !!m && m[1].charCodeAt(0) - 65 < columns && Number(m[2]) <= rows
}

export const newGrid = (): GridConfig => ({ columns: 8, rows: 8, cells: {}, chain: [] })

/** What a `coordinate-grid` block says, with anything unusable left out. */
export function readGrid(config: Record<string, unknown>): GridConfig {
  const size = (v: unknown) => (typeof v === 'number' && Number.isInteger(v) ? Math.min(MAX_SIZE, Math.max(1, v)) : 8)
  const columns = size(config.columns)
  const rows = size(config.rows)
  const cells: Record<string, GridCell> = {}
  if (config.cells && typeof config.cells === 'object') {
    for (const [square, value] of Object.entries(config.cells)) {
      if (!isSquare(square, columns, rows) || !value || typeof value !== 'object') continue
      const v = value as { text?: unknown; image?: unknown }
      cells[square] = {
        ...(typeof v.text === 'string' && v.text !== '' ? { text: v.text } : {}),
        ...(v.image && typeof v.image === 'object' ? { image: v.image as MediaReference } : {}),
      }
    }
  }
  const chain = (Array.isArray(config.chain) ? config.chain : []).filter((s) => isSquare(s, columns, rows))
  return { columns, rows, cells, chain: [...new Set(chain as string[])] }
}

/** The config as it is stored. Squares with nothing in them are left out, and squares outside a smaller grid go with the shrinking. */
export function gridConfig(grid: GridConfig): Record<string, unknown> {
  const cells = Object.fromEntries(Object.entries(grid.cells).filter(([square, cell]) => isSquare(square, grid.columns, grid.rows) && (cell.text || cell.image)))
  return { columns: grid.columns, rows: grid.rows, cells, chain: grid.chain.filter((s) => isSquare(s, grid.columns, grid.rows)) }
}

/** Squares typed as text ("d3, b7 f2"): upper case, separated by spaces or commas, anything that is not a square of the grid dropped. */
export function parseChain(text: string, columns: number, rows: number): string[] {
  return [...new Set(text.toUpperCase().split(/[\s,;>-]+/).filter((s) => isSquare(s, columns, rows)))]
}

/** The square a chain leads to from this one, or null at the end of the chain or off it. */
export function nextInChain(chain: string[], square: string): string | null {
  const i = chain.indexOf(square)
  return i >= 0 && i < chain.length - 1 ? chain[i + 1] : null
}

/** Whether any square has a hint (a text, or a picture that is chosen). */
export const hasHints = (grid: GridConfig) => Object.values(grid.cells).some((c) => c.text || (c.image && c.image.kind !== 'none'))
