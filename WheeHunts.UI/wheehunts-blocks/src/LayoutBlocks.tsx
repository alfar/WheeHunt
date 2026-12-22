import type { CSSProperties, ReactNode } from 'react'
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

interface Sides { top: number; right: number; bottom: number; left: number }

const sidesOf = (value: unknown): Sides | null => {
  const v = value as Partial<Sides> | null
  return v && typeof v.top === 'number' && typeof v.right === 'number' && typeof v.bottom === 'number' && typeof v.left === 'number' ? (v as Sides) : null
}
const px = (s: Sides) => `${s.top}px ${s.right}px ${s.bottom}px ${s.left}px`

/**
 * A picture behind the blocks in its area. `cover` fills and crops, `tile` repeats at the picture's own size, and
 * `nine-slice` is a CSS border image: the picture is cut by `slice` (pixels of the picture), the corners keep their
 * size, the sides repeat along the edges and the middle repeats both ways (`fill`). The edge widths also push the
 * content in, on top of the `padding`.
 */
export function BackdropBlock({ block, areas }: BlockProps) {
  const image = block.content.image as { url?: string | null } | null
  // A quote or backslash would end the CSS string early. Our own addresses have none; escape them anyway.
  const source = image?.url ? `url("${image.url.replace(/["\\\n]/g, encodeURIComponent)}")` : null
  const mode = str(block.content, 'mode') ?? 'cover'
  const slice = sidesOf(block.content.slice)
  const padding = sidesOf(block.content.padding)
  const margin = sidesOf(block.content.margin)

  const style: CSSProperties = {
    padding: padding ? px(padding) : '16px',
    margin: margin ? px(margin) : undefined,
  }
  if (source && mode === 'nine-slice' && slice) {
    style.borderStyle = 'solid'
    style.borderWidth = px(slice)
    style.borderImageSource = source
    style.borderImageSlice = `${slice.top} ${slice.right} ${slice.bottom} ${slice.left} fill`
    style.borderImageRepeat = 'repeat'
  } else if (source && mode === 'tile') {
    style.backgroundImage = source
    style.backgroundRepeat = 'repeat'
  } else if (source) {
    style.backgroundImage = source
    style.backgroundSize = 'cover'
    style.backgroundPosition = 'center'
  }

  return <div style={style} className="flex flex-col gap-4">{areas?.default}</div>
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
