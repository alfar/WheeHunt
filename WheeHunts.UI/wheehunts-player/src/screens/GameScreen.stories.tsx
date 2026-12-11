import { expect } from 'storybook/test'
import preview from '../../.storybook/preview'
import { characterPickerBlock, textBlock } from 'wheehunts-blocks/fixtures'
import { sampleView } from '../fixtures'
import { GameScreen } from './GameScreen'

// The whole game screen from static data. It only renders a `PlayerView` and reports taps; to play a real game,
// run the API and use the app itself.

const noop = () => {}
const noAttempt = async () => null

const meta = preview.meta({
  title: 'Screens/Game',
  component: GameScreen,
  args: {
    view: sampleView(),
    onAttempt: noAttempt,
    onOpenCard: noop,
    onTake: noop,
    onDrop: noop,
    onChooseCharacter: noop,
    onLeave: noop,
  },
})

export const InAScene = meta.story({})
export const NoCardScannedYet = meta.story({ args: { view: sampleView({ scene: null, sceneItems: [], journal: [] }) } })
/** Scanned the start code and has no role yet: the start scene is there, and its character-picker block asks who to be. */
export const ChoosingARole = meta.story({
  args: {
    view: sampleView({
      character: null,
      scene: { id: 'start', blocks: [textBlock('Welcome to the hunt', 'heading', 't1'), characterPickerBlock(null)] },
    }),
  },
  play: async ({ canvas }) => {
    await expect(canvas.getByRole('heading', { name: /hvem vil du være|who do you want to be/i })).toBeInTheDocument()
    await expect(canvas.getByRole('button', { name: 'The Mage' })).toBeInTheDocument()
  },
})
/** A scene whose plan places no status blocks: no inventory, no role name, only what the author put there. */
export const SceneWithoutStatusBlocks = meta.story({
  args: {
    view: sampleView({ scene: { id: 'plain', blocks: [textBlock('Only this.', 'heading', 'p1')] } }),
  },
})
/** What rules reveal, in the form each kind needs: a message, a letter to collect, a code, a QR code to scan. */
export const JournalOfEveryKind = meta.story({
  play: async ({ canvas }) => {
    // The QR is drawn as a picture, not printed as text.
    await expect(canvas.getByRole('img', { name: /qr/i })).toBeInTheDocument()
    await expect(canvas.queryByText('shed-entry-7f3a')).toBeNull()
  },
  args: {
    view: sampleView({
      journal: [
        { seq: 1, kind: 'text', content: 'The door opens.\nGo to the shed.', seconds: null, at: '2026-12-01T10:00:00Z' },
        { seq: 2, kind: 'letter', content: 'K', seconds: null, at: '2026-12-01T10:01:00Z' },
        { seq: 3, kind: 'ciphertext', content: 'WKH ELUG', seconds: null, at: '2026-12-01T10:02:00Z' },
        { seq: 4, kind: 'qr', content: 'shed-entry-7f3a', seconds: 3, at: '2026-12-01T10:03:00Z' },
      ],
    }),
  },
})
export const Offline =meta.story({ args: { offline: true } })
export const WithNotice = meta.story({ args: { notice: 'Den kode hører ikke til dette spil.' } })
export const GameEnded = meta.story({ args: { view: sampleView({ status: 'Ended' }) } })
