import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { vi } from 'vitest'
import { ApiError } from '../../api/ApiError'
import { ScenePanel } from './ScenePanel'

const meta = { title: 'Flow/ScenePanel', component: ScenePanel } satisfies Meta<typeof ScenePanel>
export default meta
type Story = StoryObj<typeof meta>

const scene = { id: 's1', title: 'The shed', description: 'Behind the house.', medium: 'Hybrid' as const, place: 'Garden' }
const base = { basePath: '/hunts/p1', scene, isStart: false, onSave: fn(), onMakeStart: fn(), onAddAfter: fn(), onDelete: fn() }

export const Default: Story = { args: base }

/** The start scene says so and is not offered "make start" again. */
export const StartScene: Story = { args: { ...base, isStart: true } }

export const Saving: Story = { args: { ...base, busy: true } }

export const ServerRefusedTheTitle: Story = {
  args: { ...base, error: new ApiError(400, 'scene.title.too-long', 'The title must be at most 200 characters.') },
}

/** Saving is only possible once something changed and the scene has a title; empty notes are sent as nothing. */
export const EditingAndSaving: Story = {
  args: { ...base, onSave: fn(), scene: { ...scene, description: null, place: null } },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const save = canvas.getByRole('button', { name: /^(gem|save)$/i })
    const title = canvas.getByLabelText(/^(titel|title)$/i)
    await expect(save).toBeDisabled() // nothing changed yet

    await userEvent.clear(title)
    await expect(save).toBeDisabled() // a scene needs a title
    await userEvent.type(title, 'The old shed')
    await expect(save).toBeEnabled()

    await userEvent.click(save)

    await expect(vi.mocked(args.onSave).mock.calls).toEqual([[{ title: 'The old shed', medium: 'Hybrid', place: null, description: null }]])
  },
}

/** "Make start" and "add a scene" are their own buttons: neither one also saves the form. */
export const MakingStartAndAddingAfterDoNotSave: Story = {
  args: { ...base, onSave: fn(), onMakeStart: fn(), onAddAfter: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /gør til start|make start/i }))
    await expect(args.onMakeStart).toHaveBeenCalledTimes(1)

    const next = canvas.getByLabelText(/tilføj en scene efter denne|add a scene after this one/i)
    const add = canvas.getAllByRole('button', { name: /tilføj scene|add scene/i })[0]
    await expect(add).toBeDisabled() // it needs a title
    await userEvent.type(next, '  The garden  ')
    await userEvent.click(add)

    await expect(vi.mocked(args.onAddAfter).mock.calls).toEqual([['The garden']]) // trimmed
    await expect(next).toHaveValue('') // ready for the next one
    await expect(args.onSave).not.toHaveBeenCalled()
  },
}

/** Deleting asks first, and does nothing when the answer is no. */
export const DeletingAsksFirst: Story = {
  args: { ...base, onDelete: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const original = window.confirm
    try {
      window.confirm = () => false
      await userEvent.click(canvas.getByRole('button', { name: /slet scenen|delete this scene/i }))
      await expect(args.onDelete).not.toHaveBeenCalled()

      window.confirm = () => true
      await userEvent.click(canvas.getByRole('button', { name: /slet scenen|delete this scene/i }))
      await expect(args.onDelete).toHaveBeenCalledTimes(1)
    } finally {
      window.confirm = original
    }
  },
}

/** The content of the scene (what the players see) has its own page, one link away. */
export const LinksToTheContent: Story = {
  args: base,
  play: async ({ canvasElement }) => {
    const link = within(canvasElement).getByRole('link', { name: /redigér indholdet|edit the content/i })
    await expect(link).toHaveAttribute('href', '#/hunts/p1/scenes/s1')
  },
}
