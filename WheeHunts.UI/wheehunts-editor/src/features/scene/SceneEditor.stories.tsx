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
    { id: 'code-1', type: 'code-word', config: { prompt: 'The code?' } },
  ],
}

/** Edits are kept in the story so you can type, reorder and delete blocks. */
function Stateful({ initial, error }: { initial: SceneDraft; error?: ApiError | null }) {
  const [value, setValue] = useState(initial)
  return <SceneEditor draft={value} onChange={setValue} error={error} />
}

export const Filled: Story = { render: () => <Stateful initial={draft} /> }

export const Empty: Story = {
  render: () => <Stateful initial={{ ...draft, title: '', place: null, blocks: [] }} />,
}

export const ServerRejectedABlock: Story = {
  render: () => (
    <Stateful initial={draft} error={new ApiError(400, 'rules.invalid-value', 'The text must not be empty.', { path: '$[1].text' })} />
  ),
}
