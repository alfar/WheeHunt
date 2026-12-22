import type { BlockView, ItemStack } from './types'

// Static example data for stories (the player's and the editor's), shaped as the server sends blocks to a phone.
// No behaviour. Separate entry point (`wheehunts-blocks/fixtures`), so it stays out of the apps' bundles.

export const textBlock = (content: string, style: 'body' | 'heading' | 'hint' = 'body', id = 'text-1'): BlockView =>
  ({ id, type: 'text', interactive: false, solved: false, content: { text: content, style } })

export const imageBlock: BlockView = {
  id: 'image-1', type: 'image', interactive: false, solved: false,
  content: { image: { url: 'https://placehold.co/600x300?text=A+picture' }, alt: 'A grey placeholder picture', caption: 'The old oak' },
}

/** An image block the author has not filled in yet: the server sends no image, and the block shows nothing. */
export const emptyImageBlock: BlockView = {
  id: 'image-2', type: 'image', interactive: false, solved: false,
  content: { image: null, alt: 'The screwdriver', caption: null },
}

export const hintCardBlock: BlockView = {
  id: 'hint-1', type: 'hint-card', interactive: false, solved: false,
  content: { title: 'A hint', text: 'Look under the third flowerpot.', image: { url: 'https://placehold.co/400x200?text=Flowerpots' }, imageAlt: 'Three flowerpots' },
}

/** A 2x2 sprite sheet drawn inline so stories need no network: four coloured cells, A to D. */
const spriteSheet = (() => {
  const cells = [['#ef4444', 'A'], ['#3b82f6', 'B'], ['#eab308', 'C'], ['#22c55e', 'D']]
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="200" height="200">${cells
    .map(([fill, letter], i) => `<rect x="${(i % 2) * 100}" y="${Math.floor(i / 2) * 100}" width="100" height="100" fill="${fill}"/><text x="${(i % 2) * 100 + 50}" y="${Math.floor(i / 2) * 100 + 68}" font-size="56" text-anchor="middle" fill="white">${letter}</text>`)
    .join('')}</svg>`
  return `data:image/svg+xml,${encodeURIComponent(svg)}`
})()

/** One cell of a sprite sheet: the server sends the whole sheet's address and which cell to show. */
export const spriteImageBlock = (index: number): BlockView => ({
  id: `sprite-${index}`, type: 'image', interactive: false, solved: false,
  content: { image: { url: spriteSheet, sprite: { columns: 2, rows: 2, index } }, alt: `Sprite cell ${index}`, caption: null },
})

export const sequenceMemoryBlock = (round = 3, solved = false): BlockView => ({
  id: 'sequence-1', type: 'sequence-memory', interactive: true, solved,
  content: { prompt: 'Repeat the lights.', pads: 4, speedMs: 600, round, rounds: 5, show: [0, 2, 1, 3, 3].slice(0, round) },
})

export const wireCutBlock = (cut: number[] = [], solved = false): BlockView => ({
  id: 'wire-1', type: 'wire-cut', interactive: true, solved,
  content: { prompt: 'Cut the wires in the order the manual says.', wires: ['red', 'blue', 'yellow', 'green', 'white'], cut },
})

/** Four pictures to drag to four areas; `placed` lists the pieces already in their area. Area ids are turned against the piece ids, as the server does. */
export const dragMatchBlock = (placed: number[] = [], solved = false): BlockView => {
  const pieces = ['A', 'B', 'C', 'D'].map((letter, id) => ({ id, image: { url: `https://placehold.co/120x120?text=${letter}` }, alt: `Specimen ${letter}` }))
  const targets = pieces.map((_, id) => {
    const piece = (id + pieces.length - 1) % pieces.length
    return { id, image: pieces[piece].image, piece: solved || placed.includes(piece) ? piece : null }
  })
  return { id: 'drag-1', type: 'drag-match', interactive: true, solved, content: { prompt: 'Drag each specimen to its place.', pieces, targets } }
}

export const colourMatchBlock = (solved = false): BlockView => ({
  id: 'colour-1', type: 'colour-match', interactive: true, solved,
  content: { prompt: 'Mix the colour of the garden gate.' },
})

/** A 1x1 PNG of #336699, as the server sends it when the author turns "show the target" on. */
const targetPixel = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGMwTpsJAAICATNWh+JUAAAAAElFTkSuQmCC'

export const colourMatchWithTargetBlock = (solved = false): BlockView => ({
  id: 'colour-2', type: 'colour-match', interactive: true, solved,
  content: { prompt: 'Make the right half look like the left half.', targetImage: targetPixel },
})

export const codeWordBlock =(solved = false): BlockView => ({
  id: 'code-1', type: 'code-word', interactive: true, solved, content: { prompt: 'What does the lock say?' },
})

/** SOS: three short, three long, three short. Alternating on/off lengths in units, starting with the lamp on. */
export const morseLampBlock: BlockView = {
  id: 'morse-1', type: 'morse-lamp', interactive: false, solved: false,
  content: { prompt: 'The lamp is trying to tell you something.', unitMs: 300, units: [1, 1, 1, 1, 1, 3, 3, 1, 3, 1, 3, 3, 1, 1, 1, 1, 1] },
}

/**
 * A container with blocks in its areas. A box has the areas `default` and `output` (the server sends `output` empty
 * when nothing in it is visible), columns have `left` and `right`.
 */
export const boxBlock = (
  style: 'plain' | 'card' | 'machine', title: string | null, children: BlockView[], id = 'box-1', output: BlockView[] = [],
): BlockView => ({
  id, type: 'box', interactive: false, solved: false, content: { title, style }, children: { default: children, output },
})

/** A 48 x 48 picture for the backdrop stories: 16-pixel corners (a circle each), edges of stripes, a plain middle. */
const frameSvg = `<svg xmlns="http://www.w3.org/2000/svg" width="48" height="48"><rect width="48" height="48" fill="#fef3c7"/>`
  + `<rect x="16" width="16" height="16" fill="#f59e0b"/><rect x="16" y="32" width="16" height="16" fill="#f59e0b"/>`
  + `<rect y="16" width="16" height="16" fill="#f59e0b"/><rect x="32" y="16" width="16" height="16" fill="#f59e0b"/>`
  + `<circle cx="8" cy="8" r="7" fill="#b45309"/><circle cx="40" cy="8" r="7" fill="#b45309"/>`
  + `<circle cx="8" cy="40" r="7" fill="#b45309"/><circle cx="40" cy="40" r="7" fill="#b45309"/></svg>`
const frameUrl = `data:image/svg+xml,${encodeURIComponent(frameSvg)}`

/** A backdrop with blocks in its one area. `slice` and the spaces are in pixels; the server always sends all four sides. */
export const backdropBlock = (
  mode: 'cover' | 'tile' | 'nine-slice', children: BlockView[], id = 'backdrop-1',
): BlockView => ({
  id, type: 'backdrop', interactive: false, solved: false,
  content: {
    image: { url: frameUrl },
    mode,
    slice: mode === 'nine-slice' ? { top: 16, right: 16, bottom: 16, left: 16 } : null,
    padding: { top: 8, right: 8, bottom: 8, left: 8 },
    margin: { top: 0, right: 0, bottom: 0, left: 0 },
  },
  children: { default: children },
})

export const columnsBlock = (left: BlockView[], right: BlockView[], id = 'columns-1'): BlockView => ({
  id, type: 'columns', interactive: false, solved: false, content: {}, children: { left, right },
})

export const dividerBlock: BlockView = { id: 'divider-1', type: 'divider', interactive: false, solved: false, content: {} }

export const rope: ItemStack = { item: 'rope', count: 1, name: 'A long rope', description: 'Strong enough for a tree house.', icon: null }

export const coins: ItemStack = {
  item: 'coin', count: 3, name: 'Gold coin', description: null, icon: { url: 'https://placehold.co/80x80?text=coin' },
}

/** A cell of a sprite sheet as an icon: one sheet serves many items. */
export const spriteTorch: ItemStack = {
  item: 'torch', count: 1, name: 'Torch', description: 'Still warm.', icon: { url: 'https://placehold.co/200x200?text=sheet', sprite: { columns: 2, rows: 2, index: 3 } },
}

/** An item the plan has no definition for: the id stands in for the name. */
export const undefinedItem: ItemStack = { item: 'mystery-thing', count: 2, name: 'mystery-thing', description: null, icon: null }

export const currentCharacterBlock = (name: string | null = 'The Knight'): BlockView => ({
  id: 'me-1', type: 'current-character', interactive: false, solved: false,
  content: { character: name ? { id: 'knight', name } : null },
})

export const characterPickerBlock = (currentId: string | null = 'knight', characters = [{ id: 'knight', name: 'The Knight' }, { id: 'mage', name: 'The Mage' }]): BlockView => ({
  id: 'pick-1', type: 'character-picker', interactive: false, solved: false, content: { currentId, characters },
})

export const inventoryBlock = (items: ItemStack[] = [rope, coins]): BlockView => ({
  id: 'bag-1', type: 'inventory', interactive: false, solved: false, content: { items },
})

export const roomItemsBlock = (items: ItemStack[] = [spriteTorch]): BlockView => ({
  id: 'floor-1', type: 'room-items', interactive: false, solved: false, content: { items },
})

export const unknownBlock: BlockView = {
  id: 'hologram-1', type: 'hologram', interactive: true, solved: false, content: {},
}

