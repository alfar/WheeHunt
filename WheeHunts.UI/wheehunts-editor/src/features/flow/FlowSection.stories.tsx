import { useEffect, useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { useApi } from '../../api/ApiContext'
import type { Blueprint } from '../../api/types'
import { Loading } from '../../components/ui'
import { FlowSection } from './FlowSection'
import type { Selection } from './SceneGraph'

// The whole section running against the in-memory server, as it does on the plan page: the page loads the plan
// again after every change.

const meta = { title: 'Flow/FlowSection', component: FlowSection, parameters: { mockApi: { delay: 0 } } } satisfies Meta<typeof FlowSection>
export default meta
type Story = StoryObj<typeof meta>

const noArgs = { plan: { id: '', scenes: [], connections: [], startSceneId: null }, onChanged: () => {}, selected: null, onSelect: () => {} }

function Page({ prepare }: { prepare?: (api: ReturnType<typeof useApi>, plan: Blueprint) => Promise<void> }) {
  const api = useApi()
  const [plan, setPlan] = useState<Blueprint | null>(null)
  const [selected, setSelected] = useState<Selection | null>(null)
  const [tick, setTick] = useState(0)

  useEffect(() => {
    let live = true
    void (async () => {
      const [summary] = await api.listBlueprints()
      let loaded = await api.getBlueprint(summary.id)
      if (prepare && tick === 0) {
        await prepare(api, loaded)
        loaded = await api.getBlueprint(summary.id)
      }
      if (live) setPlan(loaded)
    })()
    return () => { live = false }
    // `prepare` runs once, before the first load.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [api, tick])

  return plan ? <FlowSection plan={plan} onChanged={() => setTick((n) => n + 1)} selected={selected} onSelect={setSelected} /> : <Loading />
}

export const WithoutConnections: Story = { args: noArgs, render: () => <Page /> }

export const WithConnections: Story = {
  args: noArgs,
  render: () => (
    <Page prepare={async (api, plan) => {
      const [garden, shed, drawer] = plan.scenes
      await api.connect(plan.id, garden.id, shed.id, true)
      const locked = await api.connect(plan.id, shed.id, drawer.id, true)
      await api.updateConnection(plan.id, locked.id, { enforced: true, unlockWhen: { type: 'hasItem', item: 'key' } })
    }} />
  ),
}

/** Choosing "Connect scenes", then one scene and another, joins them, and the new connection opens for editing. */
export const ConnectingTwoScenes: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /forbind scener|connect scenes/i }))
    await expect(canvas.getByRole('status')).toHaveTextContent(/klik|click/i)

    await userEvent.click(canvas.getByRole('button', { name: /scene the garden gate/i }))
    await expect(canvas.getByRole('status')).toHaveTextContent(/the garden gate/i)
    await userEvent.click(canvas.getByRole('button', { name: /scene the shed/i }))

    // The connection is listed, and its panel opens.
    const listed = await canvas.findByRole('button', { name: /the garden gate → the shed/i })
    await expect(listed).toHaveAttribute('aria-pressed', 'true')
    await expect(canvas.getByRole('checkbox')).not.toBeChecked() // a new connection is only a suggestion
    await expect(canvas.queryByRole('status')).toBeNull() // connecting has stopped
  },
}

/** A scene cannot be connected to itself: clicking it twice just lets go of it. */
export const ClickingTheSameSceneTwiceLetsGo: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /forbind scener|connect scenes/i }))
    await userEvent.click(canvas.getByRole('button', { name: /scene the shed/i }))
    await userEvent.click(canvas.getByRole('button', { name: /scene the shed/i }))

    await expect(canvas.getByRole('status')).toHaveTextContent(/^(klik på den scene|click the scene)/i)
    await expect(canvas.queryByRole('list', { name: /forbindelser|connections/i })).toBeNull()
  },
}

/** Locking a connection: enforce it, pick an example, save, and the list shows the padlock. */
export const LockingAConnection: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan.id, plan.scenes[0].id, plan.scenes[1].id, false) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /the garden gate → the shed/i }))
    await userEvent.click(canvas.getByRole('checkbox'))
    await userEvent.click(canvas.getByRole('button', { name: /et flag er sat|a flag is set/i }))
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    // The list now says the connection is locked (the padlock in the picture is only decoration).
    await expect(await canvas.findByRole('button', { name: /the garden gate → the shed.*(låst|locked)/i })).toBeInTheDocument()
    // And the panel shows the condition as it was saved.
    await expect((canvas.getByLabelText(/betingelse for at låse op|unlock condition/i) as HTMLTextAreaElement).value).toContain('door-open')
  },
}

/** The server refuses a condition it does not know, and the message shows next to the box. */
export const ServerRefusesTheCondition: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan.id, plan.scenes[0].id, plan.scenes[1].id, true) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /the garden gate → the shed/i }))
    await userEvent.type(canvas.getByLabelText(/betingelse for at låse op|unlock condition/i), '{{"type": "weather"}')
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(await canvas.findByRole('alert')).toHaveTextContent(/weather/)
  },
}

/** Choosing a scene shows it, and the start scene is not offered "make start" again. */
export const ChoosingAScene: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /scene the shed/i }))
    await expect(canvas.getByRole('button', { name: /gør til start|make start/i })).toBeInTheDocument()

    await userEvent.click(canvas.getByRole('button', { name: /gør til start|make start/i }))
    await expect(await canvas.findByRole('button', { name: /scene the shed \(start\)/i })).toBeInTheDocument()
    await expect(canvas.queryByRole('button', { name: /gør til start|make start/i })).toBeNull()
  },
}
