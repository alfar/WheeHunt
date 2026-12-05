import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fireEvent, fn, userEvent, within } from 'storybook/test'
import { Button } from './ui'
import { Dialog } from './Dialog'

const meta = { title: 'Components/Dialog', component: Dialog } satisfies Meta<typeof Dialog>
export default meta
type Story = StoryObj<typeof meta>

const args = { open: true, onClose: fn(), title: 'A question', children: <p>Are you sure about this?</p> }

export const Open: Story = { args }

/** Opened from a button; Escape, the close button and a click outside the box all ask to close it. */
export const OpeningAndClosing: Story = {
  args,
  render: () => {
    function Page() {
      const [open, setOpen] = useState(false)
      return (
        <>
          <Button onClick={() => setOpen(true)}>Open it</Button>
          <Dialog open={open} onClose={() => setOpen(false)} title="A question">
            <label>Answer <input /></label>
          </Dialog>
        </>
      )
    }
    return <Page />
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const opener = canvas.getByRole('button', { name: 'Open it' })
    await expect(canvas.queryByRole('dialog')).toBeNull()
    await expect(canvas.queryByText(/answer/i)).toBeNull() // nothing is rendered while it is closed

    await userEvent.click(opener)
    const dialog = await canvas.findByRole('dialog', { name: 'A question' })
    await expect(dialog.contains(document.activeElement)).toBe(true) // focus moved inside

    await userEvent.keyboard('{Escape}')
    await expect(canvas.queryByRole('dialog')).toBeNull()

    await userEvent.click(opener)
    await userEvent.click(within(await canvas.findByRole('dialog')).getByRole('button', { name: /luk|close/i }))
    await expect(canvas.queryByRole('dialog')).toBeNull()

    await userEvent.click(opener)
    // A click on the dialog element itself is a click on the dim area around its content.
    fireEvent.click(await canvas.findByRole('dialog'))
    await expect(canvas.queryByRole('dialog')).toBeNull()
  },
}

/** A click inside the box does not close it. */
export const ClickingInsideDoesNotClose: Story = {
  args: { ...args, onClose: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByText('Are you sure about this?'))
    await expect(args.onClose).not.toHaveBeenCalled()
    await expect(canvas.getByRole('dialog')).toBeInTheDocument()
  },
}

/** The page decides: when it does not close the dialog, Escape leaves it open (for a save that is still running). */
export const ThePageCanRefuseToClose: Story = {
  args: { ...args, onClose: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await canvas.findByRole('dialog')

    await userEvent.keyboard('{Escape}')

    await expect(args.onClose).toHaveBeenCalledTimes(1)
    await expect(canvas.getByRole('dialog')).toBeInTheDocument()
  },
}
