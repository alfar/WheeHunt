import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import { SceneEditor, type SceneDraft } from './SceneEditor'

const meta = { title: 'Scene/SceneEditor', component: SceneEditor } satisfies Meta<typeof SceneEditor>
export default meta
type Story = StoryObj<typeof meta>

const draft: SceneDraft = {
  title: 'The garden gate',
  description: null,
  medium: 'Virtual',
  place: 'Front garden',
  blocks: [
    { id: 'text-a1', type: 'text', config: { text: 'Welcome, adventurers!', style: 'heading' } },
    { id: 'text-b2', type: 'text', config: { text: 'Find the red bucket.', style: 'body' } },
    { id: 'code-1', type: 'code-word', config: { answer: 'bucket', prompt: 'The code?' } },
    { id: 'hint-1', type: 'hint-card', config: { text: 'Look where the tools live.', image: { kind: 'slot', slot: 'toolbox' }, imageAlt: 'The toolbox' } },
    { id: 'wires-1', type: 'wire-cut', config: { wires: ['red', 'blue', 'green'], cutOrder: [2, 0, 1], prompt: 'Cut them as the manual says.' } },
  ],
  setupBlocks: [
    { id: 'step-1', section: 'setup', type: 'text', config: { text: 'Hide the red bucket behind the shed.', style: 'body' } },
    { id: 'step-2', section: 'reset', type: 'text', config: { text: 'Put the bucket back.', style: 'body' } },
  ],
}

/** Edits are kept in the story so you can type, reorder and delete blocks. */
function Stateful({ initial, error }: { initial: SceneDraft; error?: ApiError | null }) {
  const [value, setValue] = useState(initial)
  return <SceneEditor draft={value} onChange={setValue} error={error} />
}

// The stories draw through `render`, so these args only satisfy the component's required props.
const args = { draft, onChange: () => {} }

export const Filled: Story = { args, render: () => <Stateful initial={draft} /> }

export const Empty: Story = {
  args,
  render: () => <Stateful initial={{ ...draft, title: '', place: null, blocks: [], setupBlocks: [] }} />,
}

/** Every image kind in one scene: an upload, an address, a cell of a sprite sheet and a slot. */
export const AllImageKinds: Story = {
  args,
  render: () => (
    <Stateful
      initial={{
        ...draft,
        blocks: [
          { id: 'i1', type: 'image', config: { image: { kind: 'url', url: 'https://placehold.co/600x300' }, alt: 'An address' } },
          { id: 'i2', type: 'image', config: { image: { kind: 'sprite', sheet: { kind: 'asset', mediaId: 'sheet' }, columns: 2, rows: 2, index: 3 }, alt: 'A sprite cell' } },
          { id: 'i3', type: 'image', config: { image: { kind: 'slot', slot: 'screwdriver' }, alt: 'The screwdriver' } },
          { id: 'i4', type: 'image', config: { image: { kind: 'asset', mediaId: '' }, alt: 'Not uploaded yet' } },
        ],
      }}
    />
  ),
}

const containerDraft: SceneDraft = {
  ...draft,
  blocks: [
    { id: 'intro', type: 'text', config: { text: 'Welcome!', style: 'heading' } },
    {
      id: 'cols', type: 'columns', config: {},
      children: {
        left: [{ id: 'left-text', type: 'text', config: { text: 'On the left.', style: 'body' } }],
        right: [
          {
            id: 'machine', type: 'box', config: { title: 'The machine', style: 'machine' },
            children: { default: [{ id: 'machine-code', type: 'code-word', config: { answer: 'sesam' } }] },
          },
        ],
      },
    },
    { id: 'line', type: 'divider', config: {} },
  ],
}

/** Columns with a box in one of them: each area is its own list of blocks. */
export const Containers: Story = { args, render: () => <Stateful initial={containerDraft} /> }

/** A block can be moved into any container area it fits in, and back out to the top level. */
export const MovingABlockIntoAContainer: Story = {
  args,
  render: () => <Stateful initial={containerDraft} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    // The stories show the Danish editor by default.
    const leftColumn = () => within(canvas.getByRole('group', { name: /venstre kolonne|left column/i }))
    await expect(leftColumn().queryByDisplayValue('Welcome!')).toBeNull()

    // "Welcome!" is the first card; its move menu lists the areas of the columns and of the box.
    const [menu] = canvas.getAllByLabelText(/flyt til|move to/i)
    await userEvent.selectOptions(menu, 'cols/left')

    // It now sits in the left column, after the text that was already there.
    await expect(leftColumn().getByDisplayValue('Welcome!')).toBeInTheDocument()
  },
}

/** The status blocks have no settings: they only say what the player will see there. */
export const StatusBlocks: Story = {
  args,
  render: () => (
    <Stateful
      initial={{
        ...draft,
        blocks: [
          { id: 'me', type: 'current-character', config: {} },
          { id: 'pick', type: 'character-picker', config: {} },
          { id: 'bag', type: 'inventory', config: {} },
          { id: 'floor', type: 'room-items', config: {} },
        ],
      }}
    />
  ),
}

/** The server rejected a block inside a container: the message shows on that block, not on the container. */
export const ServerRejectedANestedBlock: Story = {
  args,
  render: () => (
    <Stateful
      initial={containerDraft}
      error={new ApiError(400, 'rules.invalid-value', 'The answer cannot be empty.', { path: '$[1].children.right[0].children.default[0].config.answer' })}
    />
  ),
  play: async ({ canvasElement }) => {
    // Once, on the code-word block, and not again on the box or the columns around it.
    const alert = within(canvasElement).getByRole('alert')
    await expect(alert).toHaveTextContent('The answer cannot be empty.')
    await expect(within(canvasElement).getAllByRole('alert')).toHaveLength(1)
    await expect(within(alert.closest('section')!).queryByDisplayValue('sesam')).toBeInTheDocument()
  },
}

export const ServerRejectedABlock: Story = {
  args,
  render: () => (
    <Stateful initial={draft} error={new ApiError(400, 'rules.invalid-value', 'The text must not be empty.', { path: '$[1].text' })} />
  ),
}
