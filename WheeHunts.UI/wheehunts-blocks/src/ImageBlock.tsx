import { MediaImage, type ImageView } from './MediaImage'
import { str, type BlockProps } from './types'

export function ImageBlock({ block }: BlockProps) {
  const image = block.content.image as ImageView | null | undefined
  const caption = str(block.content, 'caption')
  if (!image?.url) return null
  return (
    <figure>
      <MediaImage image={image} alt={str(block.content, 'alt') ?? ''} className="w-full rounded-lg" />
      {caption && <figcaption className="mt-1 text-center text-sm text-slate-500">{caption}</figcaption>}
    </figure>
  )
}
