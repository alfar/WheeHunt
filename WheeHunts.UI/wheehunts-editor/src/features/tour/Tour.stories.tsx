import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, waitFor, within } from 'storybook/test'
import { Dialog } from '../../components/Dialog'
import { Tour, TourButton } from './Tour'
import { resetTours } from './tourStore'

// A page with only two of the editor tour's anchors: the other steps have nothing to point at and are left out.
function Page() {
  return (
    <div className="flex h-96 gap-4">
      <nav data-tour="editor-outline" className="w-48 rounded border border-slate-300 bg-white p-3">Outline</nav>
      <section data-tour="editor-map" className="flex-1 rounded border border-slate-300 bg-white p-3">Map</section>
      <TourButton id="editor" />
      <Tour id="editor" />
    </div>
  )
}

const meta = {
  title: 'Tour/Tour',
  component: Page,
  // Every story starts as a first visit.
  beforeEach: () => resetTours(),
} satisfies Meta<typeof Page>
export default meta
type Story = StoryObj<typeof meta>

const body = () => within(document.body)
const stored = () => JSON.parse(localStorage.getItem('wheehunts.tours') ?? '{}')

/** First visit: only the offer shows, and the page can still be used. */
export const Offered: Story = {
  play: async () => {
    await expect(await body().findByRole('region', { name: /tilbud om rundvisning|tour offer/i })).toBeInTheDocument()
  },
}

/** Accept, go through the two steps that have an element on screen, and finish: it is remembered and not offered again. */
export const TakenToTheEnd: Story = {
  play: async () => {
    await userEvent.click(await body().findByRole('button', { name: /vis mig|show me/i }))
    await expect(await body().findByText(/trin 1 af 2|step 1 of 2/i)).toBeInTheDocument()
    await userEvent.click(body().getByRole('button', { name: /næste|next/i }))
    await expect(await body().findByText(/trin 2 af 2|step 2 of 2/i)).toBeInTheDocument()
    await userEvent.click(body().getByRole('button', { name: /færdig|done/i }))
    await waitFor(() => expect(body().queryByRole('dialog', { name: /rundvisning|tour/i })).toBeNull())
    await expect(stored()).toEqual({ editor: 'done' })
    await expect(body().queryByRole('region', { name: /tilbud om rundvisning|tour offer/i })).toBeNull()
  },
}

/** "No thanks" is remembered too, and the Tour button still starts it. */
export const TurnedDownThenReplayed: Story = {
  play: async () => {
    await userEvent.click(await body().findByRole('button', { name: /nej tak|no thanks/i }))
    await expect(stored()).toEqual({ editor: 'dismissed' })
    await userEvent.click(body().getByRole('button', { name: /se en kort rundvisning|take a short tour/i }))
    await expect(await body().findByText(/trin 1 af 2|step 1 of 2/i)).toBeInTheDocument()
  },
}

/** Escape ends the tour and nothing else. */
export const EscapeEnds: Story = {
  play: async () => {
    await userEvent.click(await body().findByRole('button', { name: /vis mig|show me/i }))
    await body().findByText(/trin 1 af 2|step 1 of 2/i)
    await userEvent.keyboard('{Escape}')
    await waitFor(() => expect(body().queryByText(/trin 1 af 2|step 1 of 2/i)).toBeNull())
    await expect(stored()).toEqual({ editor: 'dismissed' })
  },
}

/** A panel opened over the editor: only the panel's offer shows. The editor's waits until the panel's is answered. */
export const OneOfferAtATime: Story = {
  render: () => (
    <>
      <Page />
      <aside data-tour="panel-scene-form" className="rounded border border-slate-300 bg-white p-3">Scene panel</aside>
      <Tour id="scenePanel" />
    </>
  ),
  play: async () => {
    await expect(await body().findAllByRole('region', { name: /tilbud om rundvisning|tour offer/i })).toHaveLength(1)
    await expect(body().getByText(/åbner en scene her|opening a scene here/i)).toBeInTheDocument()
    await userEvent.click(body().getByRole('button', { name: /nej tak|no thanks/i }))
    // Now the editor's own offer is next.
    await expect(await body().findByText(/ny her|new here/i)).toBeInTheDocument()
  },
}

/** Inside a modal dialog the tour draws in the dialog itself, so it can be clicked. */
export const InsideADialog: Story = {
  render: () => (
    <Dialog open onClose={() => undefined} title="Play">
      <div data-tour="play-tabs" className="rounded border border-slate-300 p-2">Tabs</div>
      <Tour id="play" />
    </Dialog>
  ),
  play: async () => {
    await userEvent.click(await body().findByRole('button', { name: /vis mig|show me/i }))
    await body().findByText(/trin 1 af 1|step 1 of 1/i)
    await userEvent.click(body().getByRole('button', { name: /færdig|done/i }))
    await expect(stored()).toEqual({ play: 'done' })
  },
}
