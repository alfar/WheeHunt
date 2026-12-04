import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import { ConnectionPanel } from './ConnectionPanel'

const meta = { title: 'Flow/ConnectionPanel', component: ConnectionPanel } satisfies Meta<typeof ConnectionPanel>
export default meta
type Story = StoryObj<typeof meta>

const open = { type: 'state', ref: { scope: 'hunt', name: 'open' }, value: true }
const base = { fromTitle: 'Hallen', toTitle: 'Kassen', onSave: fn(), onDelete: fn() }

export const NotEnforced: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: false } },
}

/** Enforced with nothing to unlock it: it only has to be reached from the scene it leaves. */
export const EnforcedWithoutCondition: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true } },
}

export const LockedByACondition: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: open } },
}

/** The server could not read the condition and says where. */
export const ServerRejectedTheCondition: Story = {
  args: {
    ...base,
    connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: { type: 'weather' } },
    error: new ApiError(400, 'rules.unknown-type', "Unknown condition type 'weather'.", { path: '$.unlockWhen.type' }),
  },
}

export const Saving: Story = {
  args: { ...base, busy: true, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: open } },
}

/** A condition needs an enforced connection: switching enforcement off disables the box and saves no condition. */
export const TurningEnforcementOffRemovesTheCondition: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: open } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const box = canvas.getByLabelText(/betingelse for at låse op|unlock condition/i)
    await expect(box).toBeEnabled()

    await userEvent.click(canvas.getByRole('checkbox'))
    await expect(box).toBeDisabled()
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: false, unlockWhen: null })
  },
}

/** An example fills the box; saving sends it as an object, together with the enforcement. */
export const ChoosingAnExampleAndSaving: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: false } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('checkbox'))
    await userEvent.click(canvas.getByRole('button', { name: /bærer en ting|carrying an item/i }))
    await expect(canvas.getByLabelText(/betingelse for at låse op|unlock condition/i)).toHaveValue(JSON.stringify({ type: 'hasItem', item: 'key' }, null, 2))

    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: true, unlockWhen: { type: 'hasItem', item: 'key' } })
  },
}

/** Something that is not JSON, or not an object, is caught here and never sent. */
export const ABrokenConditionIsNotSent: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const box = canvas.getByLabelText(/betingelse for at låse op|unlock condition/i)
    const save = canvas.getByRole('button', { name: /^(gem|save)$/i })

    await userEvent.type(box, '{{"type": ') // an unfinished object
    await userEvent.click(save)
    await expect(canvas.getByRole('alert')).toHaveTextContent(/json/i)

    await userEvent.clear(box)
    await userEvent.type(box, '[[1, 2]')
    await userEvent.click(save)
    await expect(canvas.getByRole('alert')).toHaveTextContent(/objekt|object/i)

    await expect(args.onSave).not.toHaveBeenCalled()

    // Emptying the box is fine: it means no condition.
    await userEvent.clear(box)
    await userEvent.click(save)
    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: true, unlockWhen: null })
  },
}
