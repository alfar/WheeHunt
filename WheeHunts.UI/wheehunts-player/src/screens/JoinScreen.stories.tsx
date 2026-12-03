import preview from '../../.storybook/preview'
import { JoinScreen } from './JoinScreen'

// The join screen from static data. A file holds one meta, so the game screen has its own file.

const meta = preview.meta({
  title: 'Screens/Join',
  component: JoinScreen,
  args: { onJoin: async () => null },
})

export const Join = meta.story({})
export const JoinAfterScanningACard = meta.story({ args: { hasPendingCard: true } })
/** The phone scanned a join QR, but the game had ended: the code is filled in and the reason shown. */
export const JoinFromAQrThatFailed = meta.story({ args: { initialCode: 'ABC234', initialError: 'Der er intet spil med den kode.' } })
export const JoinWrongCode = meta.story({ args: { onJoin: async () => 'Der er intet spil med den kode.' } })
