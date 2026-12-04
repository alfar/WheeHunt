import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import type { Condition, Connection } from '../../api/types'
import { layoutScenes, nodeWidth } from './layout'
import { SceneGraph, type Selection } from './SceneGraph'

// The plan as a picture. It is laid out from the plan alone, so these stories are only data.

const meta = { title: 'Flow/SceneGraph', component: SceneGraph } satisfies Meta<typeof SceneGraph>
export default meta
type Story = StoryObj<typeof meta>

const scenes = [
  { id: 'a', title: 'Hallen' },
  { id: 'b', title: 'Kassen' },
  { id: 'c', title: 'Haven' },
  { id: 'd', title: 'Skuret' },
]

const link = (id: string, from: string, to: string, enforced = false, unlockWhen?: Condition): Connection =>
  ({ id, fromSceneId: from, toSceneId: to, enforced, unlockWhen })

const open: Condition = { type: 'state', ref: { scope: 'hunt', name: 'open' }, value: true }

const args = { scenes, connections: [], startSceneId: 'a', selected: null, onSelectScene: () => {}, onSelectConnection: () => {} }

function Interactive({ connections, startSceneId = 'a', scenes: shown = scenes, connectingFrom }: {
  connections: Connection[]; startSceneId?: string | null; scenes?: typeof scenes; connectingFrom?: string | null
}) {
  const [selected, setSelected] = useState<Selection | null>(null)
  return (
    <>
      <SceneGraph
        scenes={shown}
        connections={connections}
        startSceneId={startSceneId}
        selected={selected}
        connectingFrom={connectingFrom}
        onSelectScene={(id) => setSelected({ kind: 'scene', id })}
        onSelectConnection={(id) => setSelected({ kind: 'connection', id })}
      />
      <p data-testid="selected" className="mt-2 text-sm text-slate-500">{selected ? `${selected.kind}:${selected.id}` : 'nothing'}</p>
    </>
  )
}

/** A start scene, an enforced way (solid), a locked way (padlock) and a suggestion (dashed). */
export const Linear: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b', true), link('bc', 'b', 'c', true, open), link('cd', 'c', 'd')]} />,
}

export const NoConnectionsYet: Story = { args, render: () => <Interactive connections={[]} /> }

/** Two arrows between the same scenes are drawn side by side, not on top of each other. */
export const BothDirections: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b', true), link('ba', 'b', 'a')]} />,
}

/** Scenes the start cannot get to on its own form groups below it. */
export const SeparateGroups: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b', true), link('cd', 'c', 'd', true)]} />,
}

export const OneScene: Story = { args, render: () => <Interactive connections={[]} scenes={[scenes[0]]} /> }

export const LongTitles: Story = {
  args,
  render: () => (
    <Interactive
      connections={[link('ab', 'a', 'b', true)]}
      scenes={[{ id: 'a', title: 'The very long name of the first scene of the hunt' }, { id: 'b', title: 'Kassen' }]}
    />
  ),
}

/** A scene with no title still gets a box, with a name that says so. */
export const UntitledScene: Story = {
  args,
  render: () => <Interactive connections={[]} scenes={[{ id: 'a', title: '' }, scenes[1]]} />,
}

/** While making a connection, the scene it leaves from is outlined. */
export const ChoosingWhereAConnectionGoes: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b')]} connectingFrom="c" />,
}

/** A scene and an arrow can be chosen with a click and with the keyboard, and the choice is reported. */
export const ChoosingSceneOrConnection: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b', true, open)]} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const selected = () => canvas.getByTestId('selected').textContent

    await userEvent.click(canvas.getByRole('button', { name: /scene hallen/i }))
    await expect(selected()).toBe('scene:a')

    await userEvent.click(canvas.getByRole('button', { name: /(fra|from) hallen (til|to) kassen/i }))
    await expect(selected()).toBe('connection:ab')
    await expect(canvas.getByRole('button', { name: /(fra|from) hallen (til|to) kassen/i })).toHaveAttribute('aria-pressed', 'true')

    canvas.getByRole('button', { name: /scene kassen/i }).focus()
    await userEvent.keyboard('{Enter}')
    await expect(selected()).toBe('scene:b')
  },
}

/** The start scene says so, for people who cannot see the badge. */
export const StartSceneIsNamedAsSuch: Story = {
  args,
  render: () => <Interactive connections={[]} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByRole('button', { name: /scene hallen \(start\)/i })).toBeInTheDocument()
    await expect(canvas.getByRole('button', { name: /^scene kassen$/i })).toBeInTheDocument()
  },
}

/** Where scenes go is worked out from the connections alone, so the same plan always looks the same. */
export const LayoutFollowsTheConnections: Story = {
  args,
  render: () => <Interactive connections={[link('ab', 'a', 'b'), link('bc', 'b', 'c')]} />,
  play: async () => {
    const connections = [link('ab', 'a', 'b'), link('bc', 'b', 'c'), link('ca', 'c', 'a')] // a loop must not hang it
    const layout = layoutScenes(scenes, connections, 'a')

    // Left to right along the connections; the scene nothing leads to starts a group of its own below them.
    await expect(layout.positions.a.x).toBeLessThan(layout.positions.b.x)
    await expect(layout.positions.b.x).toBeLessThan(layout.positions.c.x)
    await expect(layout.positions.d.x).toBe(layout.positions.a.x)
    await expect(layout.positions.d.y).toBeGreaterThan(layout.positions.a.y)
    // Scenes in the same column do not overlap, and a picture is never wider than its longest chain.
    const unconnected = layoutScenes(scenes, [], 'a')
    await expect(new Set(Object.values(unconnected.positions).map((p) => p.y)).size).toBe(4)
    await expect(new Set(Object.values(unconnected.positions).map((p) => p.x)).size).toBe(1)
    await expect(unconnected.width).toBeLessThan(layout.width)
    await expect(layout.width).toBeGreaterThanOrEqual(layout.positions.c.x + nodeWidth)
    // Every box fits inside the picture.
    await expect(layout.height).toBeGreaterThanOrEqual(layout.positions.d.y + 44)
    // A second group goes below the first group, not beside it.
    const groups = layoutScenes(scenes, [link('ab', 'a', 'b'), link('cd', 'c', 'd')], 'a')
    await expect(groups.positions.c.x).toBe(groups.positions.a.x)
    await expect(groups.positions.c.y).toBeGreaterThan(groups.positions.a.y)
    await expect(groups.positions.d.y).toBe(groups.positions.c.y)
    // The same plan gives the same picture.
    await expect(layoutScenes(scenes, connections, 'a')).toEqual(layout)
    // Connections to scenes that are gone are ignored instead of breaking the picture.
    await expect(() => layoutScenes(scenes, [link('x', 'a', 'gone')], 'a')).not.toThrow()
    // Without a start scene, every scene is still placed.
    await expect(Object.keys(layoutScenes(scenes, connections, null).positions)).toHaveLength(4)
  },
}
