import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { CoordinateGridForm } from './CoordinateGridForm'

const meta = { title: 'Scene/CoordinateGridForm', component: CoordinateGridForm } satisfies Meta<typeof CoordinateGridForm>
export default meta
type Story = StoryObj<typeof meta>

function Stateful({ initial }: { initial: Record<string, unknown> }) {
  const [config, setConfig] = useState(initial)
  return (
    <>
      <CoordinateGridForm config={config} onChange={setConfig} />
      <pre data-testid="saved">{JSON.stringify(config)}</pre>
    </>
  )
}

const args = { config: {}, onChange: () => {} }
const empty = { columns: 8, rows: 8, cells: {}, chain: [] }
const saved = (canvas: ReturnType<typeof within>) => JSON.parse(canvas.getByTestId('saved').textContent!)

/** A new block: an empty 8 x 8 grid. */
export const New: Story = { args, render: () => <Stateful initial={empty} /> }

export const GivingASquareATextAndChaining: Story = {
  args,
  render: () => <Stateful initial={empty} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: 'D3' }))
    await userEvent.type(canvas.getByRole('textbox', { name: /^(tekst|text)$/i }), 'Under the stairs')
    await userEvent.click(canvas.getByRole('button', { name: /^(føj d3 til kæden|add d3 to the chain)$/i }))
    await expect(saved(canvas)).toMatchObject({ cells: { D3: { text: 'Under the stairs' } }, chain: ['D3'] })
  },
}

/** Making the grid smaller drops the squares and chain entries that fall outside it. */
export const ShrinkingDropsSquaresOutside: Story = {
  args,
  render: () => <Stateful initial={{ ...empty, cells: { H8: { text: 'far away' }, A1: { text: 'near' } }, chain: ['H8', 'A1'] }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.selectOptions(canvas.getByRole('combobox', { name: /^(kolonner|columns)$/i }), '4')
    await expect(saved(canvas)).toMatchObject({ columns: 4, cells: { A1: { text: 'near' } }, chain: ['A1'] })
    await expect(saved(canvas).cells.H8).toBeUndefined()
  },
}
