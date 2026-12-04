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

const scenes = [
  { id: '0198a1b2-0000-7000-8000-000000000001', title: 'Hallen' },
  { id: '0198a1b2-0000-7000-8000-000000000002', title: 'Kassen' },
]
const roles = [{ id: 'knight', name: 'Ridderen' }, { id: 'mage', name: 'Troldmanden' }]

const args = { items: [], onChange: () => {}, scenes, characters: roles }

function StatefulItems({ initial, error, characters = roles }: { initial: ItemDefinition[]; error?: ApiError | null; characters?: { id: string; name: string }[] }) {
  const [items, setItems] = useState(initial)
  return <ItemsEditor items={items} onChange={setItems} scenes={scenes} characters={characters} error={error} />
}

const characterArgs = { characters: [], onChange: () => {}, scenes }

function StatefulCharacters({ initial, error }: { initial: CharacterDefinition[]; error?: ApiError | null }) {
  const [characters, setCharacters] = useState(initial)
  return <CharactersEditor characters={characters} onChange={setCharacters} scenes={scenes} error={error} />
}

const items: ItemDefinition[] = [
  { id: 'nøgle', name: 'Guldnøglen', description: 'Åbner kassen.', icon: { kind: 'url', url: 'https://placehold.co/80x80?text=key' } },
  { id: 'skruetrækker', name: 'Skruetrækkeren', icon: { kind: 'slot', slot: 'screwdriver' } },
  { id: 'mønt', name: 'Mønt' },
]

export const Items: Story = { args, render: () => <StatefulItems initial={items} /> }

export const NoItems: Story = { args, render: () => <StatefulItems initial={[]} /> }

/** An item that starts on the floor of one scene and in the inventory of a role. */
export const ItemWithStartingPlaces: Story = {
  args,
  render: () => (
    <StatefulItems initial={[{ id: 'rope', name: 'Rebet', start: [{ scene: scenes[0].id, count: 2 }, { character: 'knight', count: 1 }] }]} />
  ),
}

/** A plan with no roles: the implicit team is the only one who can carry an item. */
export const StartingPlacesWithoutRoles: Story = {
  args,
  render: () => <StatefulItems characters={[]} initial={[{ id: 'rope', name: 'Rebet', start: [{ character: 'team', count: 3 }] }]} />,
}

/** Places are added one by one, never twice for the same item, and each has its own count. */
export const AddingStartingPlaces: Story = {
  args,
  render: () => <StatefulItems initial={[{ id: 'rope', name: 'Rebet' }]} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const add = () => canvas.getByRole('button', { name: /tilføj et startsted|add a starting place/i })

    await userEvent.click(add())
    const first = canvas.getByLabelText(/^(sted|place)$/i) as HTMLSelectElement
    await expect(first.value).toBe(`scene:${scenes[0].id}`) // the first free place

    await userEvent.click(add())
    const [, second] = canvas.getAllByLabelText(/^(sted|place)$/i) as HTMLSelectElement[]
    await expect(second.value).toBe(`scene:${scenes[1].id}`) // not the one already used

    // The first row no longer offers the second row's place, so one place cannot be listed twice.
    await expect(within(first).queryByRole('option', { name: /kassen/i })).toBeNull()

    await userEvent.selectOptions(second, `character:mage`)
    const counts = canvas.getAllByLabelText(/^(hvor mange|how many)$/i)
    await userEvent.clear(counts[1])
    await userEvent.type(counts[1], '3')
    await expect(counts[1]).toHaveValue(3)

    await userEvent.click(add())
    await userEvent.click(add())
    await expect(add()).toBeDisabled() // every place is in use
  },
}

/** An item that starts nowhere says so: rules can still hand it out. */
export const ItemNotPlaced: Story = { args, render: () => <StatefulItems initial={[{ id: 'rope', name: 'Rebet' }]} /> }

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
  args: characterArgs,
  render: () => <StatefulCharacters initial={[{ id: 'knight', name: 'Ridderen' }, { id: 'mage', name: 'Troldmanden', attributes: { role: 'mage' } }]} />,
}

/** A role that starts in a scene cannot be picked at the start. The other starts nowhere and can. */
export const CharacterStartingInAScene: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
  render: () => <StatefulCharacters initial={[{ id: 'thief', name: 'Tyven', startScene: scenes[1].id }, { id: 'priest', name: 'Præsten' }]} />,
}

/** Choosing a scene sets it, and choosing "nowhere" takes it away again. */
export const ChoosingWhereARoleStarts: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
  render: () => {
    function Probe() {
      const [characters, setCharacters] = useState<CharacterDefinition[]>([{ id: 'thief', name: 'Tyven', attributes: { level: 2 } }])
      return (
        <>
          <CharactersEditor characters={characters} onChange={setCharacters} scenes={scenes} />
          <pre data-testid="saved">{JSON.stringify(characters[0])}</pre>
        </>
      )
    }
    return <Probe />
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const saved = () => JSON.parse(canvas.getByTestId('saved').textContent!)
    const select = canvas.getByLabelText(/^(starter i|starts in)$/i)

    await userEvent.selectOptions(select, scenes[1].id)
    await expect(saved().startScene).toBe(scenes[1].id)
    await expect(saved().attributes).toEqual({ level: 2 }) // nothing else is lost

    await userEvent.selectOptions(select, '')
    await expect('startScene' in saved()).toBe(false)
  },
}

/** A role that points at a scene that is gone shows it, so it can be changed. */
export const CharacterStartingInAGoneScene: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
  render: () => <StatefulCharacters initial={[{ id: 'thief', name: 'Tyven', startScene: 'gone' }]} />,
}

/** Text, number and yes/no attributes, and a complex value the editor keeps but cannot edit. */
export const CharacterAttributes: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
  render: () => (
    <StatefulCharacters
      initial={[{ id: 'thief', name: 'Tyven', attributes: { role: 'thief', level: 2, sneaky: true, perks: ['lockpick'] } }]}
    />
  ),
}

/** Attributes survive being saved: the saved role has exactly the valid rows, typed as chosen. */
export const EditingAttributes: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
  render: () => {
    function Probe() {
      const [characters, setCharacters] = useState<CharacterDefinition[]>([{ id: 'thief', name: 'Tyven' }])
      return (
        <>
          <CharactersEditor characters={characters} onChange={setCharacters} scenes={scenes} />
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
  args: characterArgs,
  render: () => <StatefulCharacters initial={[]} />,
}

export const CharacterServerRejected: StoryObj<typeof CharactersEditor> = {
  args: characterArgs,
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
