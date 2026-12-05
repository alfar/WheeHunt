import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { HelpIcon } from './HelpIcon'
import { Button, SectionTitle } from './ui'

const meta = { title: 'Components/HelpIcon', component: HelpIcon } satisfies Meta<typeof HelpIcon>
export default meta
type Story = StoryObj<typeof meta>

const text = 'Things players can carry or find. Rules refer to an item by its id, so changing an id breaks the rules that use it.'

/** Closed: only a small "?" next to the title, taking no room. */
export const Closed: Story = {
  args: { topic: 'Items', children: text },
  render: (args) => <SectionTitle help={args.children}>Items</SectionTitle>,
}

/** What opening it looks like, over the content below it. */
export const OpenOverContent: Story = {
  args: { topic: 'Items', children: text },
  render: (args) => (
    <>
      <SectionTitle help={args.children}>Items</SectionTitle>
      <p className="rounded border border-dashed border-slate-300 p-6 text-slate-500">The page content under the title.</p>
    </>
  ),
  play: async ({ canvasElement }) => {
    await userEvent.click(within(canvasElement).getByRole('button', { name: /hjælp: items|help: items/i }))
  },
}

/** It opens when asked for, names its topic, and closes again with the icon, Escape or a click elsewhere. */
export const OpeningAndClosing: Story = {
  args: { topic: 'Items', children: text },
  render: (args) => (
    <>
      <SectionTitle help={args.children}>Items</SectionTitle>
      <Button>Somewhere else</Button>
    </>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const icon = canvas.getByRole('button', { name: /hjælp: items|help: items/i })
    await expect(icon).toHaveAttribute('aria-expanded', 'false')
    await expect(canvas.queryByRole('note')).toBeNull() // the text is not on the page until asked for

    await userEvent.click(icon)
    const note = canvas.getByRole('note')
    await expect(note).toHaveTextContent(/carry or find/)
    await expect(icon).toHaveAttribute('aria-expanded', 'true')
    await expect(icon).toHaveAttribute('aria-controls', note.id)

    await userEvent.click(note) // a click inside the box keeps it open
    await expect(canvas.getByRole('note')).toBeInTheDocument()

    await userEvent.click(icon)
    await expect(canvas.queryByRole('note')).toBeNull()

    await userEvent.click(icon)
    await userEvent.keyboard('{Escape}')
    await expect(canvas.queryByRole('note')).toBeNull()
    await expect(icon).toHaveAttribute('aria-expanded', 'false')

    await userEvent.click(icon)
    await userEvent.click(canvas.getByRole('button', { name: 'Somewhere else' }))
    await expect(canvas.queryByRole('note')).toBeNull()
  },
}

/** Several sections each have their own icon, and opening one does not leave another open. */
export const SeveralOnOnePage: Story = {
  args: { children: text },
  render: () => (
    <>
      <SectionTitle help="First explanation.">Roles</SectionTitle>
      <SectionTitle help="Second explanation.">Items</SectionTitle>
    </>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /(hjælp|help): roles|(hjælp|help): roller/i }))
    await expect(canvas.getByRole('note')).toHaveTextContent('First explanation.')

    await userEvent.click(canvas.getByRole('button', { name: /(hjælp|help): items/i }))
    await expect(canvas.getAllByRole('note')).toHaveLength(1)
    await expect(canvas.getByRole('note')).toHaveTextContent('Second explanation.')
  },
}

/** A title that is not plain text still gets an icon, with a general name. */
export const TitleWithoutTopic: Story = {
  args: { children: text },
  render: (args) => <SectionTitle help={args.children}><span>Items</span></SectionTitle>,
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole('button', { name: /^(hjælp|help)$/i })).toBeInTheDocument()
  },
}

/** A section without an explanation has no icon. */
export const NoHelpNoIcon: Story = {
  args: { children: text },
  render: () => <SectionTitle>Items</SectionTitle>,
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).queryByRole('button', { name: /hjælp|help/i })).toBeNull()
  },
}
