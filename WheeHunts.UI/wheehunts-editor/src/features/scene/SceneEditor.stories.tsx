import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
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

export const ServerRejectedABlock: Story = {
  args,
  render: () => (
    <Stateful initial={draft} error={new ApiError(400, 'rules.invalid-value', 'The text must not be empty.', { path: '$[1].text' })} />
  ),
}
