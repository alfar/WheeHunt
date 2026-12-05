import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { IdField } from './IdField'

const meta = { title: 'Plan/IdField', component: IdField } satisfies Meta<typeof IdField>
export default meta
type Story = StoryObj<typeof meta>

const args = { value: 'thief', others: ['priest'], onCommit: () => {} }

function Kept({ others = ['priest'] }: { others?: string[] }) {
  const [id, setId] = useState('thief')
  return (
    <>
      <IdField key={id} value={id} others={others} onCommit={setId} />
      <p data-testid="kept">{id}</p>
    </>
  )
}

export const Plain: Story = { args }

/** A new id counts when you leave the box, and not while you are still typing. */
export const CommitsWhenLeaving: Story = {
  args,
  render: () => <Kept />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const field = canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)
    await userEvent.clear(field)
    await userEvent.type(field, 'robber')
    await expect(canvas.getByTestId('kept')).toHaveTextContent('thief')

    await userEvent.tab()
    await expect(canvas.getByTestId('kept')).toHaveTextContent('robber')
  },
}

/** Enter commits too, without leaving the box. */
export const EnterCommits: Story = {
  args,
  render: () => <Kept />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const field = canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)
    await userEvent.clear(field)
    await userEvent.type(field, 'robber{Enter}')
    await expect(canvas.getByTestId('kept')).toHaveTextContent('robber')
  },
}

/** A taken id says so while typed, is not kept, and the old one comes back when leaving the box. */
export const ATakenIdIsRefused: Story = {
  args,
  render: () => <Kept />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const field = canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)
    await userEvent.clear(field)
    await userEvent.type(field, 'priest')
    await expect(canvas.getByRole('status')).toHaveTextContent(/allerede dette id|already has this id/i)
    await expect(field).toHaveAttribute('aria-invalid', 'true')

    await userEvent.tab()
    await expect(field).toHaveValue('thief')
    await expect(canvas.getByTestId('kept')).toHaveTextContent('thief')
    await expect(canvas.queryByRole('status')).toBeNull()
  },
}

/** An empty id says so and is not kept either. */
export const AnEmptyIdIsRefused: Story = {
  args,
  render: () => <Kept />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const field = canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)
    await userEvent.clear(field)
    await expect(canvas.getByRole('status')).toHaveTextContent(/id må ikke være tomt|id cannot be empty/i)

    await userEvent.tab()
    await expect(field).toHaveValue('thief')
  },
}

/** Leaving the box without changing anything changes nothing. */
export const NoChangeNoCommit: Story = {
  args: { ...args, onCommit: () => { throw new Error('should not be called') } },
  play: async ({ canvasElement }) => {
    const field = within(canvasElement).getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)
    await userEvent.click(field)
    await userEvent.tab()
    await expect(field).toHaveValue('thief')
  },
}
