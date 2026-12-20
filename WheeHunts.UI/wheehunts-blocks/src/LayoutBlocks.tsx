import type { ReactNode } from 'react'
import { str, type BlockProps } from './types'

const boxStyles: Record<string, string> = {
  plain: 'gap-4',
  card: 'gap-4 rounded-xl bg-white p-4 shadow-sm ring-1 ring-slate-200',
  // "Cut along the line": made for the printed handouts, where it has scissors; on a phone it is just a dashed frame.
  cut: 'gap-4 rounded-xl border-2 border-dashed border-slate-500 p-4',
  // The grey "machine" with the slit the reward slides out of (design.md, theme).
  machine: 'gap-4 rounded-2xl bg-slate-300 p-4 pb-6 shadow-inner ring-1 ring-slate-400',
}

/** Whether an area has anything to draw: the server sends an area whose blocks are all hidden as an empty list. */
const hasContent = (area: ReactNode) => (Array.isArray(area) ? area.length > 0 : !!area)

/**
 * A box around other blocks, with an optional title. Its `output` area is drawn only when something in it is visible,
 * and where depends on the style: below the content after a tear line (`plain`, `card`), or as a paper strip that
 * slides out of the slit (`machine`).
 */
export function BoxBlock({ block, areas }: BlockProps) {
  const title = str(block.content, 'title')
  const style = str(block.content, 'style') ?? 'plain'
  const output = hasContent(areas?.output) ? areas?.output : null
  const box = (
    <section className={`relative z-10 flex flex-col ${boxStyles[style] ?? boxStyles.plain}`}>
      {title && <h3 className="text-lg font-bold text-slate-800">{title}</h3>}
      {areas?.default}
      {style === 'machine' && <div aria-hidden="true" className="mx-auto mt-2 h-2 w-3/4 rounded-full bg-slate-700 shadow-inner" />}
      {style !== 'machine' && output && (
        <div data-testid="box-output" className="flex flex-col gap-3 border-t border-dashed border-slate-400 pt-3">{output}</div>
      )}
    </section>
  )
  if (style !== 'machine' || !output) return box

  // The paper comes out of the slit: narrower than the slit, drawn over the machine and starting at the slit's
  // middle (the machine has pb-6, so the slit sits about 28px above its bottom edge), hanging below the machine.
  return (
    <div>
      {box}
      <div data-testid="box-output" className="relative z-20 mx-auto -mt-7 flex w-[65%] flex-col gap-3 rounded-b-md border border-t-0 border-slate-300 bg-white p-3 pt-4 shadow-md">
        {output}
      </div>
    </div>
  )
}

/** Two columns on a wide screen, stacked on a phone. */
export function ColumnsBlock({ areas }: BlockProps) {
  return (
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
      <div className="flex flex-col gap-4">{areas?.left}</div>
      <div className="flex flex-col gap-4">{areas?.right}</div>
    </div>
  )
}

export function DividerBlock() {
  return <hr className="border-slate-200" />
}
