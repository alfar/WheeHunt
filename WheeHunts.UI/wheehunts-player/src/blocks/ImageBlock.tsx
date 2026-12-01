import { str, type BlockProps } from './types'

export function ImageBlock({ block }: BlockProps) {
  const url = str(block.content, 'url')
  const caption = str(block.content, 'caption')
  if (!url) return null
  return (
    <figure>
      <img src={url} alt={str(block.content, 'alt') ?? ''} className="w-full rounded-lg" />
      {caption && <figcaption className="mt-1 text-center text-sm text-slate-500">{caption}</figcaption>}
    </figure>
  )
}
