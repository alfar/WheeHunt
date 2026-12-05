import type { Meta, StoryObj } from '@storybook/react-vite'
import { useEffect, type ReactNode } from 'react'
import { expect, userEvent, within } from 'storybook/test'
import { useApi } from './api/ApiContext'
import { AppShell } from './components/AppShell'
import { Loading } from './components/ui'
import { AuthPage } from './features/auth/AuthPage'
import { HuntPage } from './features/hunts/HuntPage'
import { PlanListPage } from './features/plans/PlanListPage'
import { PlanPage } from './features/plans/PlanPage'
import { ScenePage } from './features/scene/ScenePage'
import { sampleUser } from './api/mockApi'
import { navigate } from './router'
import { Routes } from './App'
import { useState } from 'react'
import type { Blueprint } from './api/types'

// Whole pages running against the in-memory server. Each story starts from fresh sample data.

const meta = { title: 'Pages/Editor' } satisfies Meta
export default meta
type Story = StoryObj<typeof meta>

/** Signed in, with the real router: click through plans, scenes and hunts. */
export const WholeEditor: Story = {
  render: () => <Walkthrough />,
}

function Walkthrough() {
  useEffect(() => { navigate('/') }, [])
  return <AppShell user={sampleUser} onSignOut={() => {}}><Routes /></AppShell>
}

export const SignIn: Story = { render: () => <AuthPage onSignedIn={() => {}} /> }

export const PlanList: Story = { render: () => <PlanListPage /> }

function WithPlan({ children }: { children: (plan: Blueprint) => ReactNode }) {
  const api = useApi()
  const [plan, setPlan] = useState<Blueprint | null>(null)
  useEffect(() => {
    void api.listBlueprints().then(async (list) => setPlan(await api.getBlueprint(list[0].id)))
  }, [api])
  return plan ? <>{children(plan)}</> : <Loading />
}

export const PlanWithScenes: Story = {
  render: () => <WithPlan>{(plan) => <PlanPage blueprintId={plan.id} />}</WithPlan>,
}

export const SceneAutosaves: Story = {
  render: () => <WithPlan>{(plan) => <ScenePage blueprintId={plan.id} sceneId={plan.scenes[0].id} />}</WithPlan>,
}

/** The mock server rejects every block save, to see how an error appears next to the block. */
export const SceneSaveFails: Story = {
  parameters: { mockApi: { failBlocks: true } },
  render: () => <WithPlan>{(plan) => <ScenePage blueprintId={plan.id} sceneId={plan.scenes[0].id} />}</WithPlan>,
}

export const HuntWithGame: Story = {
  render: () => (
    <WithPlan>{(plan) => <HuntLoader blueprintId={plan.id} />}</WithPlan>
  ),
}

/** Roles and items are chosen in the outline and edited in the panel next to the graph, and what is typed shows in the outline at once. */
export const RolesAndItemsAreEditedInThePanel: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithPlan>{(plan) => <PlanWithRoleAndItem blueprintId={plan.id} />}</WithPlan>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /oversigt|outline/i }))
    const group = (name: RegExp) => within(canvas.getByRole('region', { name }))

    await userEvent.click(group(/^(roller|roles)$/i).getByRole('button', { name: /^priest$/i }))
    const name = canvas.getAllByLabelText(/^(navn|name)$/i)[0] // the role's own: its attributes have a name too
    await expect(name).toHaveValue('Priest')
    await userEvent.type(name, 'ess')
    await expect(group(/^(roller|roles)$/i).getByRole('button', { name: /^priestess$/i })).toBeInTheDocument()

    await userEvent.click(group(/^(ting|items)$/i).getByRole('button', { name: /^rope$/i }))
    await expect(canvas.getByRole('heading', { name: 'Rope' })).toBeInTheDocument()
    await userEvent.type(canvas.getAllByLabelText(/^(navn|name)$/i)[0], 's')
    await expect(group(/^(ting|items)$/i).getByRole('button', { name: /^ropes$/i })).toBeInTheDocument()
  },
}

/** There are no Roles or Items sections lower on the page: they live in the outline and the panel. */
export const NoRolesOrItemsSectionsOnThePage: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithPlan>{(plan) => <PlanWithRoleAndItem blueprintId={plan.id} />}</WithPlan>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await canvas.findByRole('button', { name: /oversigt|outline/i })
    await expect(canvas.queryByRole('heading', { name: /^(roller|roles)$/i })).toBeNull()
    await expect(canvas.queryByRole('heading', { name: /^(ting|items)$/i })).toBeNull()
  },
}

function PlanWithRoleAndItem({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const [ready, setReady] = useState(false)
  useEffect(() => {
    void (async () => {
      await api.setCharacters(blueprintId, [{ id: 'priest', name: 'Priest' }])
      await api.setItems(blueprintId, [{ id: 'rope', name: 'Rope' }])
      setReady(true)
    })()
  }, [api, blueprintId])
  return ready ? <PlanPage blueprintId={blueprintId} /> : <Loading />
}

/** A plan with a picture slot: the hunt asks for a photo, takes one, and then says everything is ready. */
export const HuntTakesAPhotoForASlot: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithPlan>{(plan) => <SlotHuntLoader blueprintId={plan.id} sceneId={plan.scenes[0].id} />}</WithPlan>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const input = await canvas.findByLabelText(/vælg et foto til "screwdriver"|choose a photo for "screwdriver"/i)
    await expect(canvas.getByText(/billedet "screwdriver" har endnu intet foto|picture "screwdriver" has no photo/i)).toBeInTheDocument()

    await userEvent.upload(input, new File(['x'], 'screwdriver.png', { type: 'image/png' }))

    await expect(await canvas.findByRole('img', { name: /foto af screwdriver|photo of screwdriver/i })).toBeInTheDocument()
    await expect(await canvas.findByText(/alt er klar|everything is ready/i)).toBeInTheDocument()

    await userEvent.click(canvas.getByRole('button', { name: /fjern fotoet|remove the photo/i }))
    await expect(await canvas.findByText(/billedet "screwdriver" har endnu intet foto|picture "screwdriver" has no photo/i)).toBeInTheDocument()
  },
}

function SlotHuntLoader({ blueprintId, sceneId }: { blueprintId: string; sceneId: string }) {
  const api = useApi()
  const [huntId, setHuntId] = useState<string | null>(null)
  useEffect(() => {
    void (async () => {
      await api.setBlocks(blueprintId, sceneId, [
        { id: 'tool', type: 'image', config: { image: { kind: 'slot', slot: 'screwdriver' }, alt: 'The screwdriver' } },
      ])
      setHuntId((await api.createHunt(blueprintId, null)).id)
    })()
  }, [api, blueprintId, sceneId])
  return huntId ? <HuntPage huntId={huntId} /> : <Loading />
}

function HuntLoader({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const [huntId, setHuntId] = useState<string | null>(null)
  useEffect(() => {
    void api.createHunt(blueprintId, null).then(async (hunt) => {
      await api.startSession(hunt.id)
      setHuntId(hunt.id)
    })
  }, [api, blueprintId])
  return huntId ? <HuntPage huntId={huntId} /> : <Loading />
}
