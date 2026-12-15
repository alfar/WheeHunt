import type { Meta, StoryObj } from '@storybook/react-vite'
import { fn } from 'storybook/test'
import { TourOffer, TourStepCard } from './TourCards'

const meta = {
  title: 'Tour/Cards',
  component: TourStepCard,
  args: { onBack: fn(), onNext: fn(), onSkip: fn() },
} satisfies Meta<typeof TourStepCard>
export default meta
type Story = StoryObj<typeof meta>

/** The first step: no Back button. */
export const FirstStep: Story = {
  args: { title: 'Overview', body: 'Everything you build is listed here. Click anything to edit it.', index: 0, total: 5 },
}

/** A middle step: Back and Next. */
export const MiddleStep: Story = {
  args: { title: 'The scene map', body: 'Each box is a scene. The arrows show how the children move on.', index: 2, total: 5 },
}

/** The last step: Next becomes Done. */
export const LastStep: Story = {
  args: { title: 'Share', body: 'Share part of your work as a blueprint that others can reuse.', index: 4, total: 5 },
}

/** The offer in the corner: a question, not a takeover. */
export const Offer: StoryObj<typeof TourOffer> = {
  render: () => <TourOffer text="New here? Take a short tour of the editor. It takes under a minute." onStart={fn()} onDecline={fn()} />,
}
