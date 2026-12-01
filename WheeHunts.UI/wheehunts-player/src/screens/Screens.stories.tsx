import preview from '../../.storybook/preview'
import { sampleView } from '../fixtures'
import { GameScreen } from './GameScreen'
import { JoinScreen } from './JoinScreen'

// Whole screens from static data. They only render a `PlayerView` and report taps; to play a real game, run the
// API and use the app itself.

const noop = () => {}
const noAttempt = async () => null

const joinMeta = preview.meta({
  title: 'Screens/Join',
  component: JoinScreen,
  args: { onJoin: async () => null },
})

export const Join = joinMeta.story({})
export const JoinAfterScanningACard = joinMeta.story({ args: { hasPendingCard: true } })
/** The phone scanned a join QR, but the game had ended: the code is filled in and the reason shown. */
export const JoinFromAQrThatFailed = joinMeta.story({ args: { initialCode: 'ABC234', initialError: 'Der er intet spil med den kode.' } })
export const JoinWrongCode = joinMeta.story({ args: { onJoin: async () => 'Der er intet spil med den kode.' } })

const gameMeta = preview.meta({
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

export const InAScene = gameMeta.story({})
export const NoCardScannedYet = gameMeta.story({ args: { view: sampleView({ scene: null, sceneItems: [], journal: [] }) } })
export const ChoosingARole = gameMeta.story({ args: { view: sampleView({ character: null, scene: null }) } })
export const Offline = gameMeta.story({ args: { offline: true } })
export const WithNotice = gameMeta.story({ args: { notice: 'Den kode hører ikke til dette spil.' } })
export const GameEnded = gameMeta.story({ args: { view: sampleView({ status: 'Ended' }) } })
