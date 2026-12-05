import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { vi } from 'vitest'
import { ApiError } from '../../api/ApiError'
import { Button } from '../../components/ui'
import { NewSceneDialog } from './NewSceneDialog'

const meta = { title: 'Flow/NewSceneDialog', component: NewSceneDialog } satisfies Meta<typeof NewSceneDialog>
export default meta
type Story = StoryObj<typeof meta>

const args = { open: true, onClose: fn(), onCreate: fn() }

export const Open: Story = { args }

export const Busy: Story = { args: { ...args, busy: true } }

export const ServerRefusedTheName: Story = {
  args: { ...args, error: new ApiError(400, 'scene.title.too-long', 'The title must be at most 200 characters.') },
}

const name = () => /^(navn|name)$/i
const description = () => /beskrivelse \(valgfri\)|description \(optional\)/i

/** The name is required, is trimmed, and Enter in the name box creates the scene. An empty description is sent as nothing. */
export const NameIsRequiredAndEnterCreates: Story = {
  args: { ...args, onCreate: fn() },
  play: async ({ canvasElement, args }) => {
    const dialog = within(await within(canvasElement).findByRole('dialog'))
    const create = dialog.getByRole('button', { name: /opret scene|create scene/i })
    await expect(create).toBeDisabled()

    await userEvent.type(dialog.getByLabelText(name()), '   ')
    await expect(create).toBeDisabled() // spaces are not a name

    await userEvent.type(dialog.getByLabelText(name()), 'The shed{Enter}')

    await expect(vi.mocked(args.onCreate).mock.calls).toEqual([['The shed', null]])
  },
}

/** A description is sent trimmed, and one made only of spaces counts as none. */
export const DescriptionIsOptional: Story = {
  args: { ...args, onCreate: fn() },
  play: async ({ canvasElement, args }) => {
    const dialog = within(await within(canvasElement).findByRole('dialog'))
    await userEvent.type(dialog.getByLabelText(name()), 'A')
    await userEvent.type(dialog.getByLabelText(description()), '  Behind the house.  ')
    await userEvent.click(dialog.getByRole('button', { name: /opret scene|create scene/i }))

    await userEvent.clear(dialog.getByLabelText(description()))
    await userEvent.type(dialog.getByLabelText(description()), '   ')
    await userEvent.click(dialog.getByRole('button', { name: /opret scene|create scene/i }))

    await expect(vi.mocked(args.onCreate).mock.calls).toEqual([['A', 'Behind the house.'], ['A', null]])
  },
}

/** While a scene is being made, nothing more can be created; Cancel and Escape still ask to close. */
export const BusyBlocksASecondCreate: Story = {
  args: { ...args, busy: true, onCreate: fn(), onClose: fn() },
  play: async ({ canvasElement, args }) => {
    const dialog = within(await within(canvasElement).findByRole('dialog'))
    await userEvent.type(dialog.getByLabelText(name()), 'Twice{Enter}')
    await expect(args.onCreate).not.toHaveBeenCalled()
    await expect(dialog.getByRole('button', { name: /opret scene|create scene/i })).toBeDisabled()

    await userEvent.click(dialog.getByRole('button', { name: /annuller|cancel/i }))
    await expect(args.onClose).toHaveBeenCalledTimes(1)
  },
}

/** Whatever was typed is gone when the dialog is opened again. */
export const OpensEmptyEveryTime: Story = {
  args,
  render: () => {
    function Page() {
      const [open, setOpen] = useState(false)
      return (
        <>
          <Button onClick={() => setOpen(true)}>Open it</Button>
          <NewSceneDialog open={open} onClose={() => setOpen(false)} onCreate={() => {}} />
        </>
      )
    }
    return <Page />
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: 'Open it' }))
    await userEvent.type(within(await canvas.findByRole('dialog')).getByLabelText(name()), 'Left over')
    await userEvent.keyboard('{Escape}')
    await expect(canvas.queryByRole('dialog')).toBeNull()

    await userEvent.click(canvas.getByRole('button', { name: 'Open it' }))
    const again = within(await canvas.findByRole('dialog'))
    await expect(again.getByLabelText(name())).toHaveValue('')
    await expect(again.getByLabelText(description())).toHaveValue('')
  },
}
