import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { noRefs, type PlanRefs } from './refs'
import { ItemPicker, PuzzlePicker, ScenePicker } from './pickers'

const meta = { title: 'Rules/Pickers', component: PuzzlePicker } satisfies Meta<typeof PuzzlePicker>
export default meta
type Story = StoryObj<typeof meta>

const refs: PlanRefs = {
  scenes: [{ id: 'hall', title: 'Hallen' }, { id: 'box', title: 'Kassen' }, { id: 'shed', title: 'Skuret' }],
  puzzles: [
    { id: 'gate', sceneId: 'hall', sceneTitle: 'Hallen', typeLabel: 'block.type.code-word', hint: 'Which word?', type: 'code-word' },
    { id: 'lock', sceneId: 'hall', sceneTitle: 'Hallen', typeLabel: 'block.type.code-word', hint: 'The padlock', type: 'code-word' },
    { id: 'wires', sceneId: 'box', sceneTitle: 'Kassen', typeLabel: 'block.type.wire-cut', hint: '', type: 'wire-cut' },
  ],
  items: [{ id: 'key', name: 'Key' }, { id: 'rope', name: '' }],
  roles: [],
}

const args = { value: undefined, onChange: () => {}, refs }

function Picked({ initial, only }: { initial?: string; only?: (p: PlanRefs['puzzles'][number]) => boolean }) {
  const [value, setValue] = useState<string | undefined>(initial)
  return (
    <>
      <PuzzlePicker value={value} onChange={setValue} refs={refs} only={only} />
      <p data-testid="value">{value ?? 'none'}</p>
    </>
  )
}

/** Scene first, then the puzzle in it: a scene with two puzzles asks which; the id is shown but never typed. */
export const ChoosingAPuzzleInAScene: Story = {
  args,
  render: () => <Picked />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByLabelText(/^(opgave|puzzle)$/i)).toBeDisabled() // no scene yet

    await userEvent.selectOptions(canvas.getByLabelText(/^(scene)$/i), 'hall')
    await expect(canvas.getByTestId('value')).toHaveTextContent('none') // two puzzles there: the author chooses
    await userEvent.selectOptions(canvas.getByLabelText(/^(opgave|puzzle)$/i), 'lock')

    await expect(canvas.getByTestId('value')).toHaveTextContent('lock')
    await expect(canvas.getByText(/opgavens id|puzzle id/i)).toHaveTextContent('lock')
  },
}

/** A scene with one puzzle needs no second choice. */
export const ASceneWithOnePuzzle: Story = {
  args,
  render: () => <Picked />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.selectOptions(canvas.getByLabelText(/^(scene)$/i), 'box')
    await expect(canvas.getByTestId('value')).toHaveTextContent('wires')
  },
}

/** Opens on the scene of the puzzle that is already chosen. */
export const AlreadyChosen: Story = {
  args,
  render: () => <Picked initial="lock" />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByLabelText(/^(scene)$/i)).toHaveValue('hall')
    await expect(canvas.getByLabelText(/^(opgave|puzzle)$/i)).toHaveValue('lock')
  },
}

/** Only code words can be chosen here, so the scene with only a wire puzzle is not offered. */
export const OnlyCodeWords: Story = {
  args,
  render: () => <Picked only={(p) => p.type === 'code-word'} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(within(canvas.getByLabelText(/^(scene)$/i)).queryByText('Kassen')).toBeNull()
  },
}

/** A puzzle that was deleted after a rule chose it stays visible, marked, instead of silently dropping. */
export const ThePuzzleIsGone: Story = {
  args,
  render: () => <Picked initial="deleted-block" />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByRole('option', { name: /deleted-block/ })).toBeInTheDocument()
  },
}

export const NoPuzzlesInThePlan: Story = {
  args: { ...args, refs: noRefs },
  render: (a) => <PuzzlePicker {...a} />,
}

/** Scenes and items are plain pickers; an untitled scene and a nameless item still get a readable choice. */
export const ScenesAndItems: Story = {
  args,
  render: () => (
    <div className="flex flex-col gap-3">
      <ScenePicker value="shed" onChange={() => {}} refs={refs} anyLabel="Any scene" />
      <ItemPicker value={undefined} onChange={() => {}} refs={refs} />
    </div>
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByLabelText(/^(scene)$/i)).toHaveValue('shed')
    await expect(canvas.getByRole('option', { name: 'rope' })).toBeInTheDocument()
  },
}
