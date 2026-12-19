import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { CipherForm } from './CipherForm'
import { cipherConfig, defaultAlphabet, newCipher } from './tables'

const meta = { title: 'Scene/CipherForm', component: CipherForm } satisfies Meta<typeof CipherForm>
export default meta
type Story = StoryObj<typeof meta>

function Stateful({ initial, language = 'da' }: { initial: Record<string, unknown>; language?: string }) {
  const [config, setConfig] = useState(initial)
  return (
    <>
      <CipherForm config={config} onChange={setConfig} language={language} />
      <pre data-testid="saved">{JSON.stringify(config)}</pre>
    </>
  )
}

const args = { config: {}, onChange: () => {}, language: 'da' }
const saved = (canvas: ReturnType<typeof within>) => JSON.parse(canvas.getByTestId('saved').textContent!)

export const New: Story = { args, render: () => <Stateful initial={cipherConfig(newCipher('da'))} /> }

/** The example from the Danish scouts: the keyword løbetur with a shift of 10. */
export const ShiftWithAKeyword: Story = {
  args,
  render: () => <Stateful initial={{ ...cipherConfig(newCipher('da')), cipher: 'shift', keyword: '', shift: 0 }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.type(canvas.getByLabelText(/^(nøgleord|keyword)/i), 'løbetur')
    const shift = canvas.getByLabelText(/^(forskydning|shift)/i)
    await userEvent.clear(shift)
    await userEvent.type(shift, '10')
    await expect(canvas.getByTestId('cipher-alphabet').textContent).toContain('LØBETURKMNOPQSVXYZÆÅACDFGHIJ')
    await expect(saved(canvas)).toMatchObject({ cipher: 'shift', keyword: 'løbetur', shift: 10 })
  },
}

/** A keyword cannot repeat a letter or use a letter outside the alphabet. */
export const TheKeywordKeepsEachLetterOnce: Story = {
  args,
  render: () => <Stateful initial={{ ...cipherConfig(newCipher('da')), cipher: 'shift' }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.type(canvas.getByLabelText(/^(nøgleord|keyword)/i), 'lløw1')
    await expect(saved(canvas).keyword).toBe('lø')
  },
}

/** Changing the code swaps in that code's letters (Danish pigpen has no q and w), unless the author changed them. */
export const ChangingTheCodeChangesTheLetters: Story = {
  args,
  render: () => <Stateful initial={cipherConfig(newCipher('da'))} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.selectOptions(canvas.getByLabelText(/^(kode|code)$/i), 'pigpen')
    await expect(saved(canvas).alphabet).toBe(defaultAlphabet('pigpen', 'da', 'grid'))
    await expect(saved(canvas).alphabet).toHaveLength(27)
    await userEvent.selectOptions(canvas.getByLabelText(/^(kode|code)$/i), 'morse')
    await expect(saved(canvas).alphabet).toHaveLength(29)
  },
}

/** Letters the code cannot write are named, because the server refuses them. */
export const AMessageTheCodeCannotWriteIsFlagged: Story = {
  args,
  render: () => <Stateful initial={{ ...cipherConfig(newCipher('da')), cipher: 'a1z26', message: 'hej w' }} />,
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole('alert')).toHaveTextContent('w')
  },
}

/** Braille and Morse codes can be replaced, one letter at a time; the input keeps only valid characters. */
export const ReplacingASingleCode: Story = {
  args,
  render: () => <Stateful initial={{ ...cipherConfig(newCipher('da')), cipher: 'morse', alphabet: defaultAlphabet('morse', 'da') }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByText(/^(ret koderne|change the codes)/i))
    await userEvent.type(canvas.getByRole('textbox', { name: 'W' }), '.x-')
    await expect(saved(canvas).table).toEqual({ w: '.-' })
  },
}
