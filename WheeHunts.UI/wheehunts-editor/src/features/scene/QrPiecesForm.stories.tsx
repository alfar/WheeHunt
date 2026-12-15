import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import type { PlanRefs } from '../rules/refs'
import { QrPiecesForm } from './QrPiecesForm'

const refs: PlanRefs = {
  scenes: [{ id: 'gate', title: 'The gate' }, { id: 'shed', title: 'The shed' }],
  puzzles: [],
  items: [],
  roles: [],
}

const meta = { title: 'Scene/QrPiecesForm', component: QrPiecesForm } satisfies Meta<typeof QrPiecesForm>
export default meta
type Story = StoryObj<typeof meta>

function Stateful({ initial }: { initial: Record<string, unknown> }) {
  const [config, setConfig] = useState(initial)
  return (
    <>
      <QrPiecesForm config={config} onChange={setConfig} refs={refs} />
      <pre data-testid="saved">{JSON.stringify(config)}</pre>
    </>
  )
}

const args = { config: {}, onChange: () => {}, refs }

/** A new block: no scene chosen, four pieces and none handed out yet. */
export const New: Story = { args, render: () => <Stateful initial={{ scene: '', pieces: 4, parts: [] }} /> }

export const ChoosingTheSceneAndThePieces: Story = {
  args,
  render: () => <Stateful initial={{ scene: '', pieces: 4, parts: [] }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const saved = () => JSON.parse(canvas.getByTestId('saved').textContent!)
    await userEvent.selectOptions(canvas.getByLabelText(/^(sceneen, hvis qr-kode skæres i stykker|the scene whose qr code is cut up)$/i), 'shed')
    await userEvent.click(canvas.getByRole('checkbox', { name: /^(stykke 3|piece 3)$/i }))
    await userEvent.click(canvas.getByRole('checkbox', { name: /^(stykke 1|piece 1)$/i }))
    // The parts are kept in order, however they were ticked.
    await expect(saved()).toEqual({ scene: 'shed', pieces: 4, parts: [1, 3] })
  },
}

/** Cutting into fewer pieces drops the parts that no longer exist; into more pieces adds boxes to tick. */
export const ChangingTheNumberOfPieces: Story = {
  args,
  render: () => <Stateful initial={{ scene: 'gate', pieces: 9, parts: [2, 8] }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getAllByRole('checkbox')).toHaveLength(9)
    await userEvent.selectOptions(canvas.getByLabelText(/^(antal stykker|number of pieces)$/i), '4')
    await expect(canvas.getAllByRole('checkbox')).toHaveLength(4)
    await expect(JSON.parse(canvas.getByTestId('saved').textContent!)).toEqual({ scene: 'gate', pieces: 4, parts: [2] })
  },
}
