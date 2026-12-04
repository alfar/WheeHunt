import preview from '../../.storybook/preview'
import { sampleView, textBlock } from '../fixtures'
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
export const ChoosingARole = meta.story({ args: { view: sampleView({ character: null, scene: null }) } })
/** A scene whose plan places no status blocks: no inventory, no role name, only what the author put there. */
export const SceneWithoutStatusBlocks = meta.story({
  args: {
    view: sampleView({ scene: { id: 'plain', blocks: [textBlock('Only this.', 'heading', 'p1')] } }),
  },
})
export const Offline =meta.story({ args: { offline: true } })
export const WithNotice = meta.story({ args: { notice: 'Den kode hører ikke til dette spil.' } })
export const GameEnded = meta.story({ args: { view: sampleView({ status: 'Ended' }) } })
