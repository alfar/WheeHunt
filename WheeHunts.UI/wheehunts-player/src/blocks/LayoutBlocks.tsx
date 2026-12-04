import { str, type BlockProps } from './types'

const boxStyles: Record<string, string> = {
  plain: 'gap-4',
  card: 'gap-4 rounded-xl bg-white p-4 shadow-sm ring-1 ring-slate-200',
  // The grey "machine" with the slit the reward slides out of (design.md, theme).
  machine: 'gap-4 rounded-2xl bg-slate-300 p-4 pb-6 shadow-inner ring-1 ring-slate-400',
}

/** A box around other blocks, with an optional title. */
export function BoxBlock({ block, areas }: BlockProps) {
  const title = str(block.content, 'title')
  const style = str(block.content, 'style') ?? 'plain'
  return (
    <section className={`flex flex-col ${boxStyles[style] ?? boxStyles.plain}`}>
      {title && <h3 className="text-lg font-bold text-slate-800">{title}</h3>}
      {areas?.default}
      {style === 'machine' && <div aria-hidden="true" className="mx-auto mt-2 h-2 w-3/4 rounded-full bg-slate-700 shadow-inner" />}
    </section>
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
