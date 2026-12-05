import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import type { PlanRefs } from '../rules/refs'
import { ConnectionPanel } from './ConnectionPanel'

const meta = { title: 'Flow/ConnectionPanel', component: ConnectionPanel } satisfies Meta<typeof ConnectionPanel>
export default meta
type Story = StoryObj<typeof meta>

const open = { type: 'state', ref: { scope: 'hunt', name: 'open' }, value: true }
const solved = { type: 'state', ref: { scope: 'puzzle', id: 'gate', name: 'solved' }, value: true }

const refs: PlanRefs = {
  scenes: [{ id: 'a', title: 'Hallen' }, { id: 'b', title: 'Kassen' }],
  puzzles: [
    { id: 'gate', sceneId: 'a', sceneTitle: 'Hallen', typeLabel: 'block.type.code-word', hint: 'Which word?', type: 'code-word' },
    { id: 'wires', sceneId: 'b', sceneTitle: 'Kassen', typeLabel: 'block.type.wire-cut', hint: '', type: 'wire-cut' },
  ],
  items: [{ id: 'key', name: 'Key' }],
  roles: [],
}

const base = { fromTitle: 'Hallen', toTitle: 'Kassen', refs, flags: ['open'], onSave: fn(), onDelete: fn() }

export const NotEnforced: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: false } },
}

/** Enforced with nothing to unlock it: it only has to be reached from the scene it leaves. */
export const EnforcedWithoutCondition: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true } },
}

/** A flag the rules set: shown in the builder, with the flag name suggested from the ones the plan already uses. */
export const LockedByAFlag: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: open } },
}

/** "A puzzle is solved" picks the scene first, then the puzzle in it, so no block id has to be looked up. */
export const LockedByASolvedPuzzle: Story = {
  args: { ...base, connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: solved } },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByLabelText(/^(scene)$/i)).toHaveValue('a')
    await expect(canvas.getByText(/gate/)).toHaveClass('font-mono')
  },
}

/** A condition the builder cannot show (a date window) stays as JSON and is never rewritten by the builder. */
export const LockedByAConditionOnlyJsonCanShow: Story = {
  args: {
    ...base,
    connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: { type: 'dateWindow', notBefore: '2026-12-24T10:00:00Z' } },
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const box = canvas.getByLabelText(/betingelse for at låse op|unlock condition/i) as HTMLTextAreaElement
    await expect(box.value).toContain('dateWindow')
  },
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

/** A condition needs an enforced connection: switching enforcement off hides the builder and saves no condition. */
export const TurningEnforcementOffRemovesTheCondition: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true, unlockWhen: open } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('checkbox'))
    await expect(canvas.queryByRole('button', { name: /tilføj en betingelse|add a condition/i })).toBeNull()

    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))
    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: false, unlockWhen: null })
  },
}

/** Building a lock from pickers: enforce, add a condition, choose the scene and the puzzle in it, and save. */
export const PickingAPuzzleToLockOn: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: false } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('checkbox'))
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en betingelse|add a condition/i }))

    await userEvent.selectOptions(canvas.getByLabelText(/^(scene)$/i), 'a') // one puzzle there, so it is chosen
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: true, unlockWhen: solved })
  },
}

/** A condition that is not finished (no puzzle chosen yet) says so, and is left out of what is saved. */
export const AnUnfinishedConditionIsNotSaved: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en betingelse|add a condition/i }))
    await expect(canvas.getByText(/vælg en værdi|choose a value/i)).toBeInTheDocument()

    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))
    await expect(args.onSave).toHaveBeenLastCalledWith({ enforced: true, unlockWhen: null })
  },
}

/** Something that is not JSON, or not an object, is caught in the JSON view and never becomes the condition. */
export const ABrokenJsonConditionIsReported: Story = {
  args: { ...base, onSave: fn(), connection: { id: 'c1', fromSceneId: 'a', toSceneId: 'b', enforced: true } },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /rediger som json|edit as json/i }))
    const box = canvas.getByLabelText(/betingelse for at låse op|unlock condition/i)

    await userEvent.type(box, '{{"type": ') // an unfinished object
    await expect(canvas.getByRole('alert')).toHaveTextContent(/json/i)

    await userEvent.clear(box)
    await userEvent.type(box, '[[1, 2]')
    await expect(canvas.getByRole('alert')).toHaveTextContent(/objekt|object/i)
  },
}
