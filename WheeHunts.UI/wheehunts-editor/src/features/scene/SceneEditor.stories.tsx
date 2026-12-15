import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import type { MessageKey } from '../../i18n/I18n'
import type { PlanRefs } from '../rules/refs'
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
    { id: 'hint-1', type: 'hint-card', config: { text: 'Look where the tools live.', image: { kind: 'none' }, imageAlt: 'The toolbox' } },
    { id: 'wires-1', type: 'wire-cut', config: { wires: ['red', 'blue', 'green'], cutOrder: [2, 0, 1], prompt: 'Cut them as the manual says.' } },
  ],
  setupBlocks: [
    { id: 'step-1', section: 'setup', type: 'text', config: { text: 'Hide the red bucket behind the shed.', style: 'body' } },
    { id: 'step-2', section: 'reset', type: 'text', config: { text: 'Put the bucket back.', style: 'body' } },
  ],
}

/** Edits are kept in the story so you can type, reorder and delete blocks. */
function Stateful({ initial, error, refs, view = 'list' }: { initial: SceneDraft; error?: ApiError | null; refs?: PlanRefs; view?: 'preview' | 'list' }) {
  const [value, setValue] = useState(initial)
  return (
    <>
      <SceneEditor draft={value} onChange={setValue} error={error} refs={refs} flags={['gate-open']} initialView={view} />
      <pre data-testid="saved" hidden>{JSON.stringify(value.blocks)}</pre>
    </>
  )
}

const refs: PlanRefs = {
  scenes: [{ id: 'gate', title: 'The garden gate' }, { id: 'shed', title: 'The shed' }],
  puzzles: [{ id: 'code-1', sceneId: 'gate', sceneTitle: 'The garden gate', typeLabel: 'block.type.code-word' as MessageKey, hint: 'The code?', type: 'code-word' }],
  items: [{ id: 'key', name: 'Rusty key' }],
  roles: [{ id: 'thief', name: 'The thief' }, { id: 'priest', name: 'The priest' }],
}

// The stories draw through `render`, so these args only satisfy the component's required props.
const args = { draft, onChange: () => {} }

export const Filled: Story = { args, render: () => <Stateful initial={draft} /> }

/** Blocks that show only when something holds: one has a condition, shown as a sentence that opens the builder when clicked. */
export const ShowOnlyWhen: Story = {
  args,
  render: () => (
    <Stateful
      refs={refs}
      initial={{
        ...draft,
        setupBlocks: [],
        blocks: [
          { id: 'text-a1', type: 'text', config: { text: 'Always here.', style: 'body' } },
          {
            id: 'text-b2',
            type: 'text',
            config: { text: 'You found the key!', style: 'body' },
            visibleWhen: { type: 'hasItem', item: 'key', by: 'currentScene' },
          },
        ],
      }}
    />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    // The condition shows as a sentence until it is clicked.
    await userEvent.click(canvas.getByRole('button', { name: /^(ret betingelsen|change the condition)$/i }))
    const where = canvas.getByLabelText(/^(hvor|where)$/i)
    await expect(where).toHaveValue('here')
    await userEvent.selectOptions(where, 'scene')
    // A scene is needed before the part is saved, so the condition is dropped until one is chosen.
    await userEvent.selectOptions(canvas.getByLabelText(/^(scenen|the scene)$/i), 'shed')
    await expect(JSON.parse(canvas.getByTestId('saved').textContent!)[1].visibleWhen).toEqual({
      type: 'hasItem',
      item: 'key',
      by: { scene: 'shed' },
    })
  },
}

/** Role conditions: a block for one role only, and one that needs the thief to be both in this scene and the one playing. */
export const ShowOnlyForARole: Story = {
  args,
  render: () => (
    <Stateful
      refs={refs}
      initial={{
        ...draft,
        setupBlocks: [],
        blocks: [
          { id: 'text-a1', type: 'text', config: { text: 'For the priest.', style: 'body' }, visibleWhen: { type: 'isCharacter', character: 'priest' } },
          {
            id: 'text-b2',
            type: 'text',
            config: { text: 'The thief is here.', style: 'body' },
            visibleWhen: { type: 'characterAt', character: 'thief' },
          },
        ],
      }}
    />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    // The conditions are sentences; clicking the thief's opens its builder.
    await userEvent.click(canvas.getAllByRole('button', { name: /^(ret betingelsen|change the condition)$/i })[1])
    // Ticking "must be the role being played" adds `current` to the thief condition and nothing else.
    await userEvent.click(canvas.getByRole('checkbox', { name: /skal være den rolle, der spilles|must be the role being played/i }))
    await expect(JSON.parse(canvas.getByTestId('saved').textContent!)[1].visibleWhen).toEqual({
      type: 'characterAt',
      character: 'thief',
      current: true,
    })
    // The other block is a plain role condition, read back exactly as it was written.
    await expect(JSON.parse(canvas.getByTestId('saved').textContent!)[0].visibleWhen).toEqual({ type: 'isCharacter', character: 'priest' })
  },
}

export const Empty: Story = {
  args,
  render: () => <Stateful initial={{ ...draft, title: '', place: null, blocks: [], setupBlocks: [] }} />,
}

/** Every image kind in one scene: an upload, an address, a cell of a sprite sheet and an empty one. */
export const AllImageKinds: Story = {
  args,
  render: () => (
    <Stateful
      initial={{
        ...draft,
        blocks: [
          { id: 'i1', type: 'image', config: { image: { kind: 'url', url: 'https://placehold.co/600x300' }, alt: 'An address' } },
          { id: 'i2', type: 'image', config: { image: { kind: 'sprite', sheet: { kind: 'asset', mediaId: 'sheet' }, columns: 2, rows: 2, index: 3 }, alt: 'A sprite cell' } },
          { id: 'i3', type: 'image', config: { image: { kind: 'none' }, alt: 'The screwdriver' } },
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

/** The blocks drawn as the phone draws them. Nothing is selected yet, so the panel on the right says what to do. */
export const Preview: Story = { args, render: () => <Stateful initial={draft} view="preview" refs={refs} /> }

/** Clicking a block opens its settings on the right. The puzzle itself does not react: it is a picture. */
export const ClickingABlockOpensItsSettings: Story = {
  args,
  render: () => <Stateful initial={draft} view="preview" refs={refs} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.queryByDisplayValue('Find the red bucket.')).toBeNull()
    await userEvent.click(canvas.getByText('Find the red bucket.'))
    await expect(canvas.getByDisplayValue('Find the red bucket.')).toBeInTheDocument()

    // A puzzle is picked the same way, and its answer (which the phone never sees) is in the settings.
    await userEvent.click(canvas.getByText('The code?'))
    await expect(canvas.getByDisplayValue('bucket')).toBeInTheDocument()
  },
}

/** A picture the player would not see yet (an empty one, an upload not chosen) is drawn as a placeholder, so it can be clicked. */
export const EmptyImagesAreStillClickable: Story = {
  args,
  render: () => (
    <Stateful
      view="preview"
      initial={{
        ...draft,
        blocks: [
          { id: 'i3', type: 'image', config: { image: { kind: 'none' }, alt: 'The screwdriver' } },
          { id: 'i4', type: 'image', config: { image: { kind: 'asset', mediaId: '' }, alt: 'Not uploaded yet' } },
        ],
      }}
    />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByAltText('Not uploaded yet'))
    await expect(canvas.getByDisplayValue('Not uploaded yet')).toBeInTheDocument()
    await userEvent.click(canvas.getByAltText('The screwdriver'))
    await expect(canvas.getByDisplayValue('The screwdriver')).toBeInTheDocument()
  },
}

/** A block in a container shows the container's settings above its own, so the container is easy to reach. */
export const PickingABlockInColumnsAlsoShowsTheColumns: Story = {
  args,
  render: () => <Stateful initial={containerDraft} view="preview" refs={refs} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByText('On the left.'))
    // One panel per level: the columns first (a button to pick it), then the text.
    await userEvent.click(canvas.getByRole('button', { name: /^(to kolonner|two columns)$/i }))
    await expect(canvas.queryByDisplayValue('On the left.')).toBeNull()
    await expect(canvas.getByRole('region', { name: /^(venstre kolonne|left column)$/i })).toBeInTheDocument()
  },
}

/** Adding to an area of a container from its panel: the new block is drawn in the preview and picked. */
export const AddingABlockToAColumn: Story = {
  args,
  render: () => <Stateful initial={containerDraft} view="preview" refs={refs} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByText('On the left.'))
    await userEvent.click(canvas.getByRole('button', { name: /^(to kolonner|two columns)$/i }))
    // Each area lists its blocks and ends with an add button, which opens the palette of types.
    const left = within(canvas.getByRole('region', { name: /^(venstre kolonne|left column)$/i }))
    await userEvent.click(left.getByRole('button', { name: /^\+ (tilføj en blok|add a block)$/i }))
    await userEvent.click(await within(await canvas.findByRole('dialog')).findByRole('button', { name: /^(skillelinje|divider line)$/i }))
    const saved = JSON.parse(canvas.getByTestId('saved').textContent!)
    await expect(saved[1].children.left.map((b: { type: string }) => b.type)).toEqual(['text', 'divider'])
  },
}

export const ServerRejectedABlock: Story = {
  args,
  render: () => (
    <Stateful initial={draft} error={new ApiError(400, 'rules.invalid-value', 'The text must not be empty.', { path: '$[1].text' })} />
  ),
}
