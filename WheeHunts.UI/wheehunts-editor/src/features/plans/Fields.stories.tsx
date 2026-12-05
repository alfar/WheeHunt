import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import type { CharacterDefinition, ItemDefinition } from '../../api/types'
import { ItemFields } from './ItemFields'
import { RoleFields } from './RoleFields'

// What can be said about a role and about an item: the fields of the panels next to the graph. The stories keep the
// edits, and show what would be saved as JSON, so a change can be checked.

const meta = { title: 'Plan/Fields', component: RoleFields } satisfies Meta<typeof RoleFields>
export default meta
type RoleStory = StoryObj<typeof meta>
type ItemStory = StoryObj<typeof ItemFields>

const scenes = [
  { id: '0198a1b2-0000-7000-8000-000000000001', title: 'Hallen' },
  { id: '0198a1b2-0000-7000-8000-000000000002', title: 'Kassen' },
]
const roles = [{ id: 'knight', name: 'Ridderen' }, { id: 'mage', name: 'Troldmanden' }]

const roleArgs = { role: { id: 'x', name: '' }, onChange: () => {}, scenes, otherIds: [] }
const itemArgs = { item: { id: 'x', name: '' }, onChange: () => {}, scenes, characters: roles, otherIds: [] }

function Role({ initial, otherIds = [], autoFocusName }: { initial: CharacterDefinition; otherIds?: string[]; autoFocusName?: boolean }) {
  const [role, setRole] = useState(initial)
  return (
    <>
      <RoleFields role={role} onChange={setRole} scenes={scenes} otherIds={otherIds} autoFocusName={autoFocusName} />
      <pre data-testid="saved">{JSON.stringify(role)}</pre>
    </>
  )
}

function Item({ initial, characters = roles }: { initial: ItemDefinition; characters?: { id: string; name: string }[] }) {
  const [item, setItem] = useState(initial)
  return (
    <>
      <ItemFields item={item} onChange={setItem} scenes={scenes} characters={characters} otherIds={[]} />
      <pre data-testid="saved">{JSON.stringify(item)}</pre>
    </>
  )
}

const savedOf = (canvas: ReturnType<typeof within>) => JSON.parse(canvas.getByTestId('saved').textContent!)

// ---- Roles ----

export const PlainRole: RoleStory = { args: roleArgs, render: () => <Role initial={{ id: 'knight', name: 'Ridderen' }} /> }

/** A role that starts in a scene cannot be picked when the game starts. The other starts nowhere and can. */
export const RoleStartingInAScene: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven', startScene: scenes[1].id }} />,
}

/** A role that points at a scene that is gone shows it, so it can be changed. */
export const RoleStartingInAGoneScene: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven', startScene: 'gone' }} />,
}

/** Text, number and yes/no attributes, and a complex value the editor keeps but cannot edit. */
export const RoleWithAttributes: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven', attributes: { role: 'thief', level: 2, sneaky: true, perks: ['lockpick'] } }} />,
}

/** A role that was just made has the cursor in its name. */
export const NewRoleHasTheCursorInItsName: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'role-1a2b3c4d', name: '' }} autoFocusName />,
  play: async ({ canvasElement }) => {
    await expect((await within(canvasElement).findAllByLabelText(/^(navn|name)$/i))[0]).toHaveFocus()
  },
}

/** Choosing a scene sets it, and choosing "nowhere" takes it away again, without losing anything else. */
export const ChoosingWhereARoleStarts: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven', attributes: { level: 2 } }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const select = canvas.getByLabelText(/^(starter i|starts in)$/i)

    await userEvent.selectOptions(select, scenes[1].id)
    await expect(savedOf(canvas).startScene).toBe(scenes[1].id)
    await expect(savedOf(canvas).attributes).toEqual({ level: 2 })

    await userEvent.selectOptions(select, '')
    await expect('startScene' in savedOf(canvas)).toBe(false)
  },
}

/** Attributes survive being saved: the saved role has exactly the valid rows, typed as chosen. */
export const EditingAttributes: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven' }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const attributes = () => savedOf(canvas).attributes ?? null
    await expect(attributes()).toBeNull()

    await userEvent.click(canvas.getByRole('button', { name: /tilføj en egenskab|add an attribute/i }))
    await userEvent.type(canvas.getByLabelText(/^(navn|name)$/i, { selector: 'input[maxlength="64"]' }), 'level')
    // A number kind with nothing typed yet is not valid, so nothing is saved for it.
    await userEvent.selectOptions(canvas.getByLabelText(/^(slags|kind)$/i), 'number')
    await expect(attributes()).toBeNull()
    await expect(canvas.getByRole('status')).toBeInTheDocument()

    await userEvent.type(canvas.getByLabelText(/^(værdi|value)$/i), '2')
    await expect(attributes()).toEqual({ level: 2 }) // a number, not the text "2"

    await userEvent.click(canvas.getByRole('button', { name: /tilføj en egenskab|add an attribute/i }))
    const names = canvas.getAllByLabelText(/^(navn|name)$/i, { selector: 'input[maxlength="64"]' })
    await userEvent.type(names[1], 'level') // the same name again
    await expect(canvas.getAllByRole('status')).toHaveLength(1)
    await expect(attributes()).toEqual({ level: 2 }) // the repeated row is not saved
  },
}

/** The id only changes once it is finished (when leaving the box), and never to one that is taken. */
export const ARolesIdChangesWhenFinished: RoleStory = {
  args: roleArgs,
  render: () => <Role initial={{ id: 'thief', name: 'Tyven' }} otherIds={['priest']} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const id = () => canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)

    await userEvent.clear(id())
    await userEvent.type(id(), 'robber')
    await expect(savedOf(canvas).id).toBe('thief') // still typing: nothing has changed yet
    await userEvent.tab()
    await expect(savedOf(canvas).id).toBe('robber')

    await userEvent.clear(id())
    await userEvent.type(id(), 'priest')
    await userEvent.tab()
    await expect(savedOf(canvas).id).toBe('robber') // taken: kept as it was
    await expect(id()).toHaveValue('robber')
  },
}

// ---- Items ----

export const PlainItem: ItemStory = {
  args: itemArgs,
  render: () => <Item initial={{ id: 'nøgle', name: 'Guldnøglen', description: 'Åbner kassen.', icon: { kind: 'url', url: 'https://placehold.co/80x80?text=key' } }} />,
}

/** An item that starts on the floor of one scene and in the inventory of a role. */
export const ItemWithStartingPlaces: ItemStory = {
  args: itemArgs,
  render: () => <Item initial={{ id: 'rope', name: 'Rebet', start: [{ scene: scenes[0].id, count: 2 }, { character: 'knight', count: 1 }] }} />,
}

/** A plan with no roles: the implicit team is the only one who can carry an item. */
export const StartingPlacesWithoutRoles: ItemStory = {
  args: itemArgs,
  render: () => <Item characters={[]} initial={{ id: 'rope', name: 'Rebet', start: [{ character: 'team', count: 3 }] }} />,
}

/** An item that starts nowhere says so: rules can still hand it out. */
export const ItemNotPlaced: ItemStory = { args: itemArgs, render: () => <Item initial={{ id: 'rope', name: 'Rebet' }} /> }

/** An item whose icon is a cell of a sprite sheet, so one picture serves many items. */
export const ItemWithSpriteIcon: ItemStory = {
  args: itemArgs,
  render: () => (
    <Item initial={{ id: 'torch', name: 'Torch', icon: { kind: 'sprite', sheet: { kind: 'url', url: 'https://placehold.co/200x200' }, columns: 2, rows: 2, index: 3 } }} />
  ),
}

/** Clearing the description takes it out of what is saved, instead of saving an empty one. */
export const ClearingTheDescriptionRemovesIt: ItemStory = {
  args: itemArgs,
  render: () => <Item initial={{ id: 'a', name: 'First', description: 'Gone soon.' }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.clear(canvas.getByDisplayValue('Gone soon.'))
    await expect('description' in savedOf(canvas)).toBe(false)
  },
}

/** Places are added one by one, never twice for the same item, and each has its own count. */
export const AddingStartingPlaces: ItemStory = {
  args: itemArgs,
  render: () => <Item initial={{ id: 'rope', name: 'Rebet' }} />,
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

    await userEvent.selectOptions(second, 'character:mage')
    const counts = canvas.getAllByLabelText(/^(hvor mange|how many)$/i)
    await userEvent.clear(counts[1])
    await userEvent.type(counts[1], '3')
    await expect(counts[1]).toHaveValue(3)
    await expect(savedOf(canvas).start).toEqual([{ scene: scenes[0].id, count: 1 }, { character: 'mage', count: 3 }])

    await userEvent.click(add())
    await userEvent.click(add())
    await expect(add()).toBeDisabled() // every place is in use
  },
}
