import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { ChessDiagramForm } from './ChessDiagramForm'

const meta = { title: 'Scene/ChessDiagramForm', component: ChessDiagramForm } satisfies Meta<typeof ChessDiagramForm>
export default meta
type Story = StoryObj<typeof meta>

function Stateful({ initial }: { initial: Record<string, unknown> }) {
  const [config, setConfig] = useState(initial)
  return (
    <>
      <ChessDiagramForm config={config} onChange={setConfig} />
      <pre data-testid="saved">{JSON.stringify(config)}</pre>
    </>
  )
}

const args = { config: {}, onChange: () => {} }
const empty = { pieces: [], highlights: [], limit: false, coordinates: true }
const saved = (canvas: ReturnType<typeof within>) => JSON.parse(canvas.getByTestId('saved').textContent!)
const square = (canvasElement: HTMLElement, s: string) => canvasElement.querySelector(`[data-square="${s}"]`)!

/** A new block: an empty board, white pawn selected. */
export const New: Story = { args, render: () => <Stateful initial={empty} /> }

export const PlacingPiecesAndHighlights: Story = {
  args,
  render: () => <Stateful initial={empty} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /^(hvid konge|white king)$/i }))
    await userEvent.click(square(canvasElement, 'e1'))
    await userEvent.click(canvas.getByRole('button', { name: /^(fremhæv felter|highlight squares)$/i }))
    await userEvent.click(square(canvasElement, 'e4'))
    await expect(saved(canvas)).toMatchObject({ pieces: [{ square: 'e1', piece: 'wK' }], highlights: ['e4'] })
    // The same square again takes the highlight off.
    await userEvent.click(square(canvasElement, 'e4'))
    await expect(saved(canvas).highlights).toEqual([])
  },
}

/** With the limit on, an exhausted piece cannot be picked and a pawn is refused on the last rank. */
export const TheLimitStopsExtraPieces: Story = {
  args,
  render: () => <Stateful initial={{ ...empty, limit: true, pieces: [{ square: 'e1', piece: 'wK' }] }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByRole('button', { name: /^(hvid konge|white king)$/i })).toBeDisabled()
    await userEvent.click(canvas.getByRole('button', { name: /^(hvid bonde|white pawn)$/i }))
    await userEvent.click(square(canvasElement, 'a8'))
    await expect(saved(canvas).pieces).toHaveLength(1)
    await userEvent.click(square(canvasElement, 'a2'))
    await expect(saved(canvas).pieces).toHaveLength(2)
  },
}

/** A position with two kings cannot be limited. */
export const TheLimitCannotBeSwitchedOnForTooManyPieces: Story = {
  args,
  render: () => <Stateful initial={{ ...empty, pieces: [{ square: 'a1', piece: 'wK' }, { square: 'a2', piece: 'wK' }] }} />,
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole('checkbox', { name: /^(begræns til de normale brikker|limit to the normal set of pieces)$/i })).toBeDisabled()
  },
}
