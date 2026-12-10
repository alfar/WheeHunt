import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { vi } from 'vitest'
import type { CharacterDefinition, Connection, ItemDefinition } from '../../api/types'
import { buildOutline, type OutlineNode } from './outline'
import { PlanOutline } from './PlanOutline'

const meta = { title: 'Flow/PlanOutline', component: PlanOutline } satisfies Meta<typeof PlanOutline>
export default meta
type Story = StoryObj<typeof meta>

const scenes = [
  { id: 'a', title: 'Hall', medium: 'Virtual' as const },
  { id: 'b', title: 'Box', medium: 'Physical' as const },
  { id: 'c', title: '', medium: 'Hybrid' as const },
]

const connections: Connection[] = [
  { id: 'ab', fromSceneId: 'a', toSceneId: 'b', enforced: true },
  { id: 'bc', fromSceneId: 'b', toSceneId: 'c', enforced: true, unlockWhen: { type: 'hasItem', item: 'key' } },
  { id: 'ac', fromSceneId: 'a', toSceneId: 'c', enforced: false },
]

const characters: CharacterDefinition[] = [
  { id: 'thief', name: 'Thief', startScene: 'a' },
  { id: 'priest', name: 'Priest' },
  { id: 'mage', name: '', startScene: 'b' },
]

const items: ItemDefinition[] = [
  { id: 'key', name: 'Key', start: [{ scene: 'a', count: 2 }, { character: 'thief', count: 3 }] },
  { id: 'rope', name: 'Rope' },
  { id: 'coin', name: 'Coin', start: [{ scene: 'b', count: 1 }, { scene: 'gone', count: 1 }] },
]

const args = {
  basePath: '/hunts/p1', scenes, connections, characters, items, startSceneId: 'a', selected: null, open: true,
  onToggle: fn(), onSelect: fn(),
  onAddScene: fn(), onAddRole: fn(), onAddItem: fn(), onAddConnection: fn(), canAddConnection: true,
}

/** Closed until it is wanted: only the button, with how many things the plan has. */
export const Closed: Story = { args: { ...args, open: false } }

/** Open: a group each for scenes, roles, items and connections. The scenes start folded. */
export const Open: Story = { args }

export const EmptyPlan: Story = {
  args: { ...args, scenes: [], connections: [], characters: [], items: [], startSceneId: null },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getAllByText(/ingen endnu|none yet/i)).toHaveLength(4) // one per group
  },
}

/** Unfolding a scene shows what is tied to it: connections leaving it, roles that start in it, items on its floor. */
export const UnfoldedScene: Story = {
  args,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const scenes = within(canvas.getByRole('region', { name: /^(scener|scenes)$/i }))
    await expect(scenes.queryByRole('button', { name: /^thief$/i })).toBeNull() // folded: nothing under the scene yet

    await userEvent.click(scenes.getByRole('button', { name: /(fold|unfold).*hall|hall.*(fold|ud)/i }))

    await expect(scenes.getByRole('button', { name: /^box.*(håndhævet|enforced)/i })).toBeInTheDocument() // the connection to Box
    await expect(scenes.getByRole('button', { name: /^thief$/i })).toBeInTheDocument()
    await expect(scenes.getByRole('button', { name: /key.*×2/i })).toBeInTheDocument() // two keys lie in the hall

    // The thief carries three keys: they hang under the thief.
    await userEvent.click(scenes.getByRole('button', { name: /(fold|unfold).*thief|thief.*(fold|ud)/i }))
    await expect(scenes.getByRole('button', { name: /key.*×3/i })).toBeInTheDocument()
  },
}

/** A group folds away with its header and comes back. */
export const FoldingAGroup: Story = {
  args,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const header = canvas.getByRole('button', { name: /^(roller|roles) \(3\)$/i })
    const roles = within(canvas.getByRole('region', { name: /^(roller|roles)$/i }))
    await expect(header).toHaveAttribute('aria-expanded', 'true')
    await expect(roles.getByRole('button', { name: /priest/i })).toBeInTheDocument()

    await userEvent.click(header)
    await expect(header).toHaveAttribute('aria-expanded', 'false')
    await expect(roles.queryByRole('button', { name: /priest/i })).toBeNull()

    await userEvent.click(header)
    await expect(roles.getByRole('button', { name: /priest/i })).toBeInTheDocument()
  },
}

/** Clicking a name chooses that thing, of whatever kind, to open in the panel. */
export const ClickingChoosesTheThing: Story = {
  args: { ...args, onSelect: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const group = (name: RegExp) => within(canvas.getByRole('region', { name }))

    await userEvent.click(group(/^(scener|scenes)$/i).getByRole('button', { name: /^box/i }))
    await expect(args.onSelect).toHaveBeenLastCalledWith({ kind: 'scene', id: 'b' })

    await userEvent.click(group(/^(forbindelser|connections)$/i).getByRole('button', { name: /hall → box/i }))
    await expect(args.onSelect).toHaveBeenLastCalledWith({ kind: 'connection', id: 'ab' })

    await userEvent.click(group(/^(roller|roles)$/i).getByRole('button', { name: /^priest$/i }))
    await expect(args.onSelect).toHaveBeenLastCalledWith({ kind: 'role', id: 'priest' })

    await userEvent.click(group(/^(ting|items)$/i).getByRole('button', { name: /rope/i }))
    await expect(args.onSelect).toHaveBeenLastCalledWith({ kind: 'item', id: 'rope' })
  },
}

/** Each group has a "+" for making a new one. A connection needs two scenes, so its "+" is off until there are two. */
export const EachGroupCanMakeANewOne: Story = {
  args: { ...args, onAddScene: fn(), onAddRole: fn(), onAddItem: fn(), onAddConnection: fn() },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /^(ny scene|new scene)$/i }))
    await userEvent.click(canvas.getByRole('button', { name: /^(ny rolle|new role)$/i }))
    await userEvent.click(canvas.getByRole('button', { name: /^(ny ting|new item)$/i }))
    await userEvent.click(canvas.getByRole('button', { name: /^(ny forbindelse|new connection)$/i }))

    await expect([args.onAddScene, args.onAddRole, args.onAddItem, args.onAddConnection].map((f) => vi.mocked(f).mock.calls.length)).toEqual([1, 1, 1, 1])
  },
}

export const ConnectionNeedsTwoScenes: Story = {
  args: { ...args, scenes: [scenes[0]], connections: [], canAddConnection: false },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole('button', { name: /^(ny forbindelse|new connection)$/i })).toBeDisabled()
  },
}

/** Every role lists the items it carries, also a role that starts in no scene. Roles that carry nothing have nothing to unfold. */
export const RolesListTheirItems: Story = {
  args,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = within(canvas.getByRole('region', { name: /^(roller|roles)$/i }))
    await expect(roles.queryByRole('button', { name: /key/i })).toBeNull() // folded

    await userEvent.click(roles.getByRole('button', { name: /(fold|unfold).*thief|thief.*(fold|ud)/i }))
    await expect(roles.getByRole('button', { name: /key.*×3/i })).toBeInTheDocument()

    await expect(roles.queryByRole('button', { name: /(fold|unfold).*priest/i })).toBeNull() // the priest carries nothing
  },
}

/** What is open in the panel is marked in the outline, whatever its kind. */
export const AnOpenRoleIsMarked: Story = {
  args: { ...args, selected: { kind: 'role', id: 'priest' } },
  play: async ({ canvasElement }) => {
    const roles = within(within(canvasElement).getByRole('region', { name: /^(roller|roles)$/i }))
    await expect(roles.getByRole('button', { name: /^priest$/i })).toHaveAttribute('aria-pressed', 'true')
    await expect(roles.getByRole('button', { name: /^thief$/i })).toHaveAttribute('aria-pressed', 'false')
  },
}

/** The scene or connection shown in the graph's panel is marked in the outline. */
export const SelectedIsMarked: Story = {
  args: { ...args, selected: { kind: 'connection', id: 'bc' } },
  play: async ({ canvasElement }) => {
    const connections = within(within(canvasElement).getByRole('region', { name: /^(forbindelser|connections)$/i }))
    await expect(connections.getByRole('button', { name: /box → /i })).toHaveAttribute('aria-pressed', 'true')
    await expect(connections.getByRole('button', { name: /hall → box/i })).toHaveAttribute('aria-pressed', 'false')
  },
}

/** Opens and closes with its button. */
export const OpeningAndClosing: Story = {
  args,
  render: () => {
    function Page() {
      const [open, setOpen] = useState(false)
      return <PlanOutline {...args} open={open} onToggle={() => setOpen((o) => !o)} />
    }
    return <Page />
  },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const toggle = canvas.getByRole('button', { name: /oversigt|outline/i })
    await expect(toggle).toHaveTextContent('(12)') // 3 scenes, 3 roles, 3 items and 3 connections
    await expect(toggle).toHaveAttribute('aria-expanded', 'false')
    await expect(canvas.queryByRole('region')).toBeNull()

    await userEvent.click(toggle)
    await expect(canvas.getAllByRole('region')).toHaveLength(4)

    await userEvent.click(toggle)
    await expect(canvas.queryByRole('region')).toBeNull()
  },
}

// ---- The tree itself ----

const find = (nodes: OutlineNode[], key: string): OutlineNode | undefined =>
  nodes.flatMap(function walk(n): OutlineNode[] { return [n, ...n.children.flatMap(walk)] }).find((n) => n.key === key)

/** Where things hang is worked out from the plan alone, so it can be checked without drawing anything. */
export const TreeHangsThingsUnderTheirScene: Story = {
  args,
  play: async () => {
    const outline = buildOutline({ scenes, connections, characters, items, startSceneId: 'a' }, '(untitled)')

    // Under the hall: its two connections, the thief who starts there, and the keys on the floor.
    const hall = outline.scenes[0]
    await expect(hall.children.map((c) => `${c.kind}:${c.id}`)).toEqual(['connection:ab', 'connection:ac', 'role:thief', 'item:key'])
    await expect(hall.badges).toEqual([{ kind: 'start' }])
    await expect(find(outline.scenes, 'scene:a/item:key')!.badges).toEqual([{ kind: 'count', count: 2 }])

    // The thief carries three keys, which hang under the thief (and a lone item has no count badge).
    await expect(find(outline.scenes, 'scene:a/role:thief/item:key')!.badges).toEqual([{ kind: 'count', count: 3 }])
    await expect(find(outline.scenes, 'scene:b/item:coin')!.badges).toEqual([])

    // A role that starts nowhere hangs under no scene, but is in its group; the group lists everything, and every
    // role there lists the items it carries (the thief carries the three keys).
    await expect(find(outline.scenes, 'scene:a/role:priest')).toBeUndefined()
    await expect(find(outline.roles, 'role:thief/item:key')!.badges).toEqual([{ kind: 'count', count: 3 }])
    await expect(find(outline.roles, 'role:priest')!.children).toEqual([])
    await expect(outline.roles.map((r) => r.id)).toEqual(['thief', 'priest', 'mage'])
    await expect(outline.items.map((i) => i.id)).toEqual(['key', 'rope', 'coin'])

    // The same thing in several places has a different key in each, so rows never clash.
    const keys = [...outline.scenes, ...outline.roles, ...outline.items, ...outline.connections]
      .flatMap(function walk(n): OutlineNode[] { return [n, ...n.children.flatMap(walk)] }).map((n) => n.key)
    await expect(new Set(keys).size).toBe(keys.length)
  },
}

/** Names that are empty fall back, a place that is gone is ignored, and locks and enforcement are told apart. */
export const TreeFallbacksAndBadges: Story = {
  args,
  play: async () => {
    const outline = buildOutline({ scenes, connections, characters, items, startSceneId: null }, '(untitled)')

    await expect(outline.scenes[2].label).toBe('(untitled)') // a scene without a title
    await expect(outline.roles[2].label).toBe('mage') // a role without a name shows its id
    await expect(outline.connections.map((c) => c.label)).toEqual(['Hall → Box', 'Box → (untitled)', 'Hall → (untitled)'])
    await expect(outline.connections.map((c) => c.badges)).toEqual([[{ kind: 'enforced' }], [{ kind: 'locked' }], []])
    await expect(outline.scenes.flatMap((s) => s.badges)).toEqual([]) // no start scene
    // The coin's place "gone" is not a scene: it hangs under no scene at all.
    await expect(find(outline.scenes, 'scene:b/item:coin')).toBeDefined()
    await expect(outline.scenes.flatMap((s) => s.children).filter((c) => c.id === 'coin')).toHaveLength(1)
  },
}
