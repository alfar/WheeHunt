import type { BlockView, PlayerView } from './api/types'

// Static example data for stories. No behaviour: these are only the shapes the server sends.

export const textBlock = (content: string, style: 'body' | 'heading' | 'hint' = 'body', id = 'text-1'): BlockView =>
  ({ id, type: 'text', interactive: false, solved: false, content: { text: content, style } })

export const imageBlock: BlockView = {
  id: 'image-1', type: 'image', interactive: false, solved: false,
  content: { url: 'https://placehold.co/600x300?text=A+picture', alt: 'A grey placeholder picture', caption: 'The old oak' },
}

export const hintCardBlock: BlockView = {
  id: 'hint-1', type: 'hint-card', interactive: false, solved: false,
  content: { title: 'A hint', text: 'Look under the third flowerpot.', image: { url: 'https://placehold.co/400x200?text=Flowerpots', alt: 'Three flowerpots' } },
}

export const codeWordBlock = (solved = false): BlockView => ({
  id: 'code-1', type: 'code-word', interactive: true, solved, content: { prompt: 'What does the lock say?' },
})

/** SOS: three short, three long, three short. Alternating on/off lengths in units, starting with the lamp on. */
export const morseLampBlock: BlockView = {
  id: 'morse-1', type: 'morse-lamp', interactive: false, solved: false,
  content: { prompt: 'The lamp is trying to tell you something.', unitMs: 300, units: [1, 1, 1, 1, 1, 3, 3, 1, 3, 1, 3, 3, 1, 1, 1, 1, 1] },
}

export const unknownBlock: BlockView = {
  id: 'wire-1', type: 'wire-cut', interactive: true, solved: false, content: {},
}

export const sampleView = (patch: Partial<PlayerView> = {}): PlayerView => ({
  sessionId: 'sample',
  status: 'Active',
  version: 3,
  title: 'Summer treasure hunt',
  character: { id: 'knight', name: 'The Knight' },
  characters: [{ id: 'knight', name: 'The Knight' }, { id: 'mage', name: 'The Mage' }],
  scene: {
    id: 'garden',
    blocks: [textBlock('The garden gate', 'heading', 't1'), textBlock('Welcome, adventurers! Find the red container that carries water.', 'body', 't2'), codeWordBlock()],
  },
  inventory: [{ item: 'rope', count: 1 }, { item: 'coin', count: 3 }],
  sceneItems: [{ item: 'torch', count: 1 }],
  journal: [{ seq: 1, kind: 'text', content: 'A note: "Go to the shed."', seconds: null, at: '2026-12-01T10:00:00Z' }],
  ...patch,
})
