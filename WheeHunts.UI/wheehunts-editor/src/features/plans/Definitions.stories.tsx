import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import type { CharacterDefinition, ItemDefinition } from '../../api/types'
import { CharactersEditor } from './CharactersEditor'
import { ItemsEditor } from './ItemsEditor'

// The editors for the roles and the items of a plan. Edits are kept in the story so you can type, add and delete.

const meta = { title: 'Plan/Definitions', component: ItemsEditor } satisfies Meta<typeof ItemsEditor>
export default meta
type Story = StoryObj<typeof meta>

const args = { items: [], onChange: () => {} }

function StatefulItems({ initial, error }: { initial: ItemDefinition[]; error?: ApiError | null }) {
  const [items, setItems] = useState(initial)
  return <ItemsEditor items={items} onChange={setItems} error={error} />
}

function StatefulCharacters({ initial, error }: { initial: CharacterDefinition[]; error?: ApiError | null }) {
  const [characters, setCharacters] = useState(initial)
  return <CharactersEditor characters={characters} onChange={setCharacters} error={error} />
}

const items: ItemDefinition[] = [
  { id: 'nøgle', name: 'Guldnøglen', description: 'Åbner kassen.', icon: { kind: 'url', url: 'https://placehold.co/80x80?text=key' } },
  { id: 'skruetrækker', name: 'Skruetrækkeren', icon: { kind: 'slot', slot: 'screwdriver' } },
  { id: 'mønt', name: 'Mønt' },
]

export const Items: Story = { args, render: () => <StatefulItems initial={items} /> }

export const NoItems: Story = { args, render: () => <StatefulItems initial={[]} /> }

/** An item whose icon is a cell of a sprite sheet, so one picture serves many items. */
export const ItemWithSpriteIcon: Story = {
  args,
  render: () => (
    <StatefulItems
      initial={[{ id: 'torch', name: 'Torch', icon: { kind: 'sprite', sheet: { kind: 'url', url: 'https://placehold.co/200x200' }, columns: 2, rows: 2, index: 3 } }]}
    />
  ),
}

/** The server refused the second item: the message shows on that item only. */
export const ServerRejectedAnItem: Story = {
  args,
  render: () => (
    <StatefulItems initial={items} error={new ApiError(400, 'rules.invalid-value', 'Use letters, digits, - and _.', { path: '$[1].id' })} />
  ),
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getAllByRole('alert')).toHaveLength(1)
  },
}

/** Adding gives a new item with its own id, clearing the description removes it, and an item can be deleted. */
export const AddEditAndDelete: Story = {
  args,
  render: () => <StatefulItems initial={[{ id: 'a', name: 'First', description: 'Gone soon.' }]} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en ting|add an item/i }))
    await expect(canvas.getAllByLabelText(/^(navn|name)$/i)).toHaveLength(2)

    await userEvent.clear(canvas.getByDisplayValue('Gone soon.'))
    await expect(canvas.queryByDisplayValue('Gone soon.')).toBeNull()

    await userEvent.click(canvas.getAllByRole('button', { name: /slet|delete/i })[0])
    await expect(canvas.getAllByLabelText(/^(navn|name)$/i)).toHaveLength(1)
  },
}

export const Characters: StoryObj<typeof CharactersEditor> = {
  args: { characters: [], onChange: () => {} },
  render: () => <StatefulCharacters initial={[{ id: 'knight', name: 'Ridderen' }, { id: 'mage', name: 'Troldmanden', attributes: { role: 'mage' } }]} />,
}

/** Text, number and yes/no attributes, and a complex value the editor keeps but cannot edit. */
export const CharacterAttributes: StoryObj<typeof CharactersEditor> = {
  args: { characters: [], onChange: () => {} },
  render: () => (
    <StatefulCharacters
      initial={[{ id: 'thief', name: 'Tyven', attributes: { role: 'thief', level: 2, sneaky: true, perks: ['lockpick'] } }]}
    />
  ),
}

/** Attributes survive being saved: the saved role has exactly the valid rows, typed as chosen. */
export const EditingAttributes: StoryObj<typeof CharactersEditor> = {
  args: { characters: [], onChange: () => {} },
  render: () => {
    function Probe() {
      const [characters, setCharacters] = useState<CharacterDefinition[]>([{ id: 'thief', name: 'Tyven' }])
      return (
        <>
          <CharactersEditor characters={characters} onChange={setCharacters} />
          <pre data-testid="saved">{JSON.stringify(characters[0]?.attributes ?? null)}</pre>
        </>
      )
    }
    return <Probe />
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const saved = () => canvas.getByTestId('saved').textContent
    await expect(saved()).toBe('null')

    await userEvent.click(canvas.getByRole('button', { name: /tilføj en egenskab|add an attribute/i }))
    await userEvent.type(canvas.getByLabelText(/^(navn|name)$/i, { selector: 'input[maxlength="64"]' }), 'level')
    // A number kind with nothing typed yet is not valid, so nothing is saved for it.
    await userEvent.selectOptions(canvas.getByLabelText(/^(slags|kind)$/i), 'number')
    await expect(saved()).toBe('null')
    await expect(canvas.getByRole('status')).toBeInTheDocument()

    await userEvent.type(canvas.getByLabelText(/^(værdi|value)$/i), '2')
    await expect(saved()).toBe('{"level":2}') // a number, not the text "2"

    await userEvent.click(canvas.getByRole('button', { name: /tilføj en egenskab|add an attribute/i }))
    const names = canvas.getAllByLabelText(/^(navn|name)$/i, { selector: 'input[maxlength="64"]' })
    await userEvent.type(names[1], 'level') // the same name again
    await expect(canvas.getAllByRole('status')).toHaveLength(1)
    await expect(saved()).toBe('{"level":2}') // the repeated row is not saved
  },
}

export const NoCharacters: StoryObj<typeof CharactersEditor> = {
  args: { characters: [], onChange: () => {} },
  render: () => <StatefulCharacters initial={[]} />,
}

export const CharacterServerRejected: StoryObj<typeof CharactersEditor> = {
  args: { characters: [], onChange: () => {} },
  render: () => (
    <StatefulCharacters
      initial={[{ id: 'a', name: 'A' }, { id: 'a', name: 'B' }]}
      error={new ApiError(400, 'rules.duplicate-id', "Character id 'a' is used twice.", { path: '$[1].id' })}
    />
  ),
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getAllByRole('alert')).toHaveLength(1)
  },
}
