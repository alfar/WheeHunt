import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { LetterGridForm } from './LetterGridForm'
import { letterGridConfig, makeGrid } from './model'

const meta = { title: 'Scene/LetterGridForm', component: LetterGridForm } satisfies Meta<typeof LetterGridForm>
export default meta
type Story = StoryObj<typeof meta>

function Stateful() {
  const [config, setConfig] = useState(letterGridConfig(makeGrid('', 6, 6, 'cutout', 'da')))
  return (
    <>
      <LetterGridForm config={config} onChange={setConfig} language="da" />
      <pre data-testid="saved">{JSON.stringify(config)}</pre>
    </>
  )
}

const args = { config: {}, onChange: () => {}, language: 'da' }

/** A new block: an empty 6 x 6 grid of filler. */
export const New: Story = { args, render: () => <Stateful /> }

/** The word ends up in the grid, in reading order, where the stored positions say. */
export const TypingAWord: Story = {
  args,
  render: () => <Stateful />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.type(canvas.getByRole('textbox', { name: /^(ordet|the word)$/i }), 'fyrtårn')
    const saved = JSON.parse(canvas.getByTestId('saved').textContent!)
    await expect(saved.word).toBe('FYRTÅRN')
    await expect(saved.positions).toHaveLength(7)
    await expect(saved.positions.map((p: number) => saved.letters[p]).join('')).toBe('FYRTÅRN')
  },
}
