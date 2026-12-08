import { MediaImage, type ImageView } from './MediaImage'
import { str, type BlockProps } from './types'

export function HintCardBlock({ block }: BlockProps) {
  const title = str(block.content, 'title')
  const image = block.content.image as ImageView | null | undefined
  return (
    <article className="rounded-xl bg-amber-50 p-4 shadow-sm ring-1 ring-amber-200">
      {title && <h3 className="mb-1 text-lg font-bold text-amber-900">{title}</h3>}
      <p className="whitespace-pre-line text-base text-amber-950">{str(block.content, 'text')}</p>
      <MediaImage image={image} alt={str(block.content, 'imageAlt') ?? ''} className="mt-3 w-full rounded-lg" />
    </article>
  )
}
