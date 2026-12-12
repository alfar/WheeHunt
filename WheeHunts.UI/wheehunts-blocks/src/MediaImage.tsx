import { useEffect, useState } from 'react'

/**
 * A picture as the server resolved it (src/WheeHunts.Api/Attachments/PlayerViewMedia.cs): an address, plus a
 * `sprite` when the picture is one cell of a sprite sheet and the address is the whole sheet.
 * `url` is null when the picture is gone (an image deleted since) or not there yet (an empty image the author has not filled in yet).
 */
export interface ImageView {
  url?: string | null
  sprite?: { columns: number; rows: number; index: number }
}

/** Draws any resolved picture: a plain image, or one cell of a sprite sheet. Draws nothing when there is no address. */
export function MediaImage({ image, alt, className = '' }: { image: ImageView | null | undefined; alt: string; className?: string }) {
  if (!image?.url) return null
  if (image.sprite) return <SpriteCell url={image.url} sprite={image.sprite} alt={alt} className={className} />
  return <img src={image.url} alt={alt} className={className} />
}

function SpriteCell({ url, sprite, alt, className }: { url: string; sprite: NonNullable<ImageView['sprite']>; alt: string; className: string }) {
  const { columns, rows, index } = sprite
  // The shape of a cell follows from the sheet's size, so it is only known once the sheet has loaded. Until then, square.
  const [aspect, setAspect] = useState(1)
  useEffect(() => {
    const sheet = new Image()
    sheet.onload = () => setAspect((sheet.naturalWidth / columns) / (sheet.naturalHeight / rows))
    sheet.src = url
  }, [url, columns, rows])

  const column = index % columns
  const row = Math.floor(index / columns)
  // background-position percentages are relative to the space left over, so a cell at the far edge is 100%.
  const x = columns > 1 ? (column / (columns - 1)) * 100 : 0
  const y = rows > 1 ? (row / (rows - 1)) * 100 : 0

  return (
    <div
      role="img"
      aria-label={alt}
      className={className}
      style={{
        aspectRatio: String(aspect),
        backgroundImage: `url("${url}")`,
        backgroundSize: `${columns * 100}% ${rows * 100}%`,
        backgroundPosition: `${x}% ${y}%`,
        backgroundRepeat: 'no-repeat',
      }}
    />
  )
}
