import { expect, fn, userEvent } from 'storybook/test'
import preview from '../../.storybook/preview'
import { StartChoiceScreen } from './StartChoiceScreen'

const meta = preview.meta({
  title: 'Screens/StartChoice',
  component: StartChoiceScreen,
  args: { onContinue: fn(), onStartNew: fn() },
})

/** The phone already has a game and scanned the start code again. */
export const ContinueOrStartNew = meta.story({
  play: async ({ canvas, args }) => {
    await userEvent.click(canvas.getByRole('button', { name: /fortsæt|continue/i }))
    await expect(args.onContinue).toHaveBeenCalled()
    await userEvent.click(canvas.getByRole('button', { name: /nyt spil|new game/i }))
    await expect(args.onStartNew).toHaveBeenCalled()
  },
})
