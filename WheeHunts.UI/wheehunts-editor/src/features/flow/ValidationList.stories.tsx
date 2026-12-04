import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { ValidationList } from './ValidationList'

const meta = { title: 'Flow/ValidationList', component: ValidationList } satisfies Meta<typeof ValidationList>
export default meta
type Story = StoryObj<typeof meta>

const titles: Record<string, string> = { a: 'Hallen', b: 'Kassen' }
const sceneTitle = (id: string) => titles[id] ?? id

export const NothingToReport: Story = { args: { issues: [], sceneTitle } }

/** Every kind of finding, each worded for the author. */
export const EveryKind: Story = {
  args: {
    sceneTitle,
    issues: [
      { severity: 'error', code: 'blueprint.no-start-scene' },
      { severity: 'warning', code: 'blueprint.empty' },
      { severity: 'warning', code: 'scene.unreachable', subject: 'b' },
      { severity: 'warning', code: 'connection.lock.unsatisfiable', subject: 'c1', parameters: { from: 'a', to: 'b' } },
      { severity: 'warning', code: 'item.unknown', subject: 'nøgle' },
      { severity: 'warning', code: 'hunt.slot.missing', subject: 'screwdriver' },
    ],
  },
}

/** A code from a newer server is shown, never hidden. */
export const UnknownCode: Story = {
  args: { sceneTitle, issues: [{ severity: 'warning', code: 'something.new' }] },
}

/** Only the findings about a scene or a connection can be shown on the graph. */
export const ShowOnTheGraph: Story = {
  args: {
    sceneTitle,
    onShow: fn(),
    issues: [
      { severity: 'warning', code: 'scene.unreachable', subject: 'b' },
      { severity: 'warning', code: 'item.unknown', subject: 'nøgle' },
    ],
  },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const buttons = canvas.getAllByRole('button', { name: /^(vis|show)$/i })

    await expect(buttons).toHaveLength(1) // the unknown item has nothing to show
    await userEvent.click(buttons[0])
    await expect(args.onShow).toHaveBeenCalledWith(expect.objectContaining({ code: 'scene.unreachable', subject: 'b' }))
  },
}
