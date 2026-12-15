export interface Box { top: number; left: number; width: number; height: number }
export interface Size { width: number; height: number }
export type Side = 'bottom' | 'top' | 'right' | 'left'

export interface Placement { top: number; left: number; side: Side | 'inside' }

/**
 * Where a step card goes (in viewport coordinates): beside the highlighted element on the first side with room, nudged
 * to stay on screen. When the element is so large that no side has room (the scene map fills most of the page), the
 * card sits inside it, near its top.
 */
export function placeCard(
  target: Box, card: Size, view: Size,
  prefer: readonly Side[] = ['bottom', 'right', 'left', 'top'], gap = 12, margin = 8,
): Placement {
  const clampX = (x: number) => Math.max(margin, Math.min(x, view.width - card.width - margin))
  const clampY = (y: number) => Math.max(margin, Math.min(y, view.height - card.height - margin))
  const centreX = target.left + target.width / 2 - card.width / 2
  const centreY = target.top + target.height / 2 - card.height / 2

  for (const side of prefer) {
    const spot = {
      bottom: { top: target.top + target.height + gap, left: centreX },
      top: { top: target.top - card.height - gap, left: centreX },
      right: { top: centreY, left: target.left + target.width + gap },
      left: { top: centreY, left: target.left - card.width - gap },
    }[side]
    // Above and below may be nudged sideways, and left and right up or down, but never closer to the element.
    const fits = side === 'top' || side === 'bottom'
      ? spot.top >= margin && spot.top + card.height <= view.height - margin
      : spot.left >= margin && spot.left + card.width <= view.width - margin
    if (fits) return { top: clampY(spot.top), left: clampX(spot.left), side }
  }

  return { top: clampY(Math.max(target.top, 0) + 16), left: clampX(centreX), side: 'inside' }
}
