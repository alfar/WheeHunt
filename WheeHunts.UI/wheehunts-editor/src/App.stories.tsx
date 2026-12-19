import type { Meta, StoryObj } from '@storybook/react-vite'
import { useEffect, type ReactNode } from 'react'
import { expect, userEvent, within } from 'storybook/test'
import { useApi } from './api/ApiContext'
import { AppShell } from './components/AppShell'
import { Loading } from './components/ui'
import { AuthPage } from './features/auth/AuthPage'
import { BlueprintsPage, HuntsPage } from './features/plans/PlanListPages'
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

/** Signed in, with the real router: click through hunts, blueprints and scenes. */
export const WholeEditor: Story = {
  render: () => <Walkthrough />,
}

function Walkthrough() {
  useEffect(() => { navigate('/') }, [])
  return <AppShell user={sampleUser} onSignOut={() => {}}><Routes /></AppShell>
}

export const SignIn: Story = { render: () => <AuthPage onSignedIn={() => {}} /> }

/** The author's hunts. */
export const Hunts: Story = { render: () => <HuntsPage /> }

/** The author's own blueprints. */
export const Blueprints: Story = { render: () => <BlueprintsPage /> }

function WithBlueprint({ children }: { children: (plan: Blueprint) => ReactNode }) {
  const api = useApi()
  const [plan, setPlan] = useState<Blueprint | null>(null)
  useEffect(() => {
    void api.listBlueprints().then(async (list) => setPlan(await api.getBlueprint(list[0].id)))
  }, [api])
  return plan ? <>{children(plan)}</> : <Loading />
}

export const BlueprintWithScenes: Story = {
  render: () => <WithBlueprint>{(plan) => <PlanPage kind="blueprint" planId={plan.id} />}</WithBlueprint>,
}

export const SceneAutosaves: Story = {
  render: () => <WithBlueprint>{(plan) => <ScenePage kind="blueprint" planId={plan.id} sceneId={plan.scenes[0].id} />}</WithBlueprint>,
}

/** The scene editor: a tree of what the scene holds, the phone preview in the middle, the picked thing's settings on the right. */
export const SceneTreePreviewAndPanel: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <ScenePage kind="blueprint" planId={plan.id} sceneId={plan.scenes[0].id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const tree = within(await canvas.findByRole('navigation', { name: /sceneens indhold|contents of the scene/i }))
    // The details are what the panel shows to begin with.
    await expect(await canvas.findByLabelText(/^(titel|title)$/i)).toBeInTheDocument()
    // A block added from the palette is picked, and its panel offers a condition.
    await userEvent.click(tree.getByRole('button', { name: /^(\+ tilføj en blok|\+ add a block)$/i }))
    const palette = within(await within(canvasElement.ownerDocument.body).findByRole('dialog'))
    await userEvent.click((await palette.findAllByRole('button', { name: /^(?!✕|luk|close)/i }))[0])
    await expect(await canvas.findByText(/^(vises altid|always shown)$/i)).toBeInTheDocument()
    await userEvent.click(canvas.getByRole('button', { name: /^(\+ tilføj en betingelse|\+ add a condition)$/i }))
  },
}

/** The mock server rejects every block save, to see how an error appears next to the block. */
export const SceneSaveFails: Story = {
  parameters: { mockApi: { failBlocks: true } },
  render: () => <WithBlueprint>{(plan) => <ScenePage kind="blueprint" planId={plan.id} sceneId={plan.scenes[0].id} />}</WithBlueprint>,
}

export const HuntWithGame: Story = {
  render: () => (
    <WithBlueprint>{(plan) => <HuntLoader blueprintId={plan.id} />}</WithBlueprint>
  ),
}

/** The tree on the left of the editor, which is always open. Waiting for it is waiting for the plan to have loaded. */
const tree = (canvas: ReturnType<typeof within>) => canvas.findByRole('navigation', { name: /planens indhold|contents of the plan/i })

/** A button in the bar above the editor or in the map's toolbar, by its name in either language. */
const barButton = async (canvas: ReturnType<typeof within>, name: RegExp) => userEvent.click(await canvas.findByRole('button', { name }))

/** Roles and items are chosen in the tree and edited in the panel beside the map, and what is typed shows in the tree at once. */
export const RolesAndItemsAreEditedInThePanel: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <PlanWithRoleAndItem blueprintId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await tree(canvas)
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

/** There are no Roles or Items sections on the page: they live in the tree and the panel. */
export const NoRolesOrItemsSectionsOnThePage: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <PlanWithRoleAndItem blueprintId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await tree(canvas)
    await expect(canvas.queryByRole('heading', { name: /^(roller|roles)$/i })).toBeNull()
    await expect(canvas.queryByRole('heading', { name: /^(ting|items)$/i })).toBeNull()
  },
}

function PlanWithRoleAndItem({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const [ready, setReady] = useState(false)
  useEffect(() => {
    void (async () => {
      const ref = { kind: 'blueprint' as const, id: blueprintId }
      await api.setCharacters(ref, [{ id: 'priest', name: 'Priest' }])
      await api.setItems(ref, [{ id: 'rope', name: 'Rope' }])
      setReady(true)
    })()
  }, [api, blueprintId])
  return ready ? <PlanPage kind="blueprint" planId={blueprintId} /> : <Loading />
}

/** A hunt with a picture still empty: the Check dialog lists it as to do, with a button that goes to the block. */
export const HuntListsWhatIsStillToDo: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <EmptyPictureHuntLoader blueprintId={plan.id} sceneId={plan.scenes[0].id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await barButton(canvas, /^(tjek jagt|check hunt)/i)
    await expect(await canvas.findByText(/feltet "image" stadig tomt|field "image" is still empty/i)).toBeInTheDocument()
    await expect(canvas.getAllByRole('button', { name: /^(vis|show)$/i }).length).toBeGreaterThan(0)
  },
}

/** In the Share dialog: pick a scene, name it, and the lift makes a blueprint. */
export const LiftScenesIntoBlueprint: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <HuntLoader blueprintId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await barButton(canvas, /^(del|share)$/i)
    const picker = within(await canvas.findByRole('group', { name: /scener, der skal med|scenes to take along/i }))
    await userEvent.click(picker.getAllByRole('checkbox')[0])
    await userEvent.type(canvas.getAllByLabelText(/^(titel|title)$/i).at(-1)!, 'My piece')
    await userEvent.click(canvas.getByRole('button', { name: /^(lav plan|make blueprint)$/i }))
    await expect(await canvas.findByText(/planen er lavet: my piece|blueprint made: my piece/i)).toBeInTheDocument()
  },
}

/** In the Blueprints dialog: adding a blueprint copies its scenes into the hunt, unconnected. */
export const AddBlueprintToHunt: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <HuntLoader blueprintId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await barButton(canvas, /^(planer|blueprints)$/i)
    await userEvent.click((await canvas.findAllByRole('button', { name: /^(tilføj|add)$/i }))[0])
    await expect(await canvas.findByText(/er endnu ikke forbundet|not connected to the rest yet/i)).toBeInTheDocument()
  },
}

/** A blueprint published by someone else is listed with what it suits and needs, and adding it gives a physical scene to connect. */
export const AddPublishedBlueprintToHunt: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <HuntLoader blueprintId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await barButton(canvas, /^(planer|blueprints)$/i)
    const recipes = within(await canvas.findByRole('region', { name: /udgivet af andre|published by others/i }))
    // What it needs, by name. The title "Padlocked box" would match a shorter pattern too, and the names only appear
    // once the material catalogue has loaded, so this waits for them.
    await expect(await recipes.findByText(/padlock, 3 digits/i)).toBeInTheDocument()
    await userEvent.click(recipes.getByRole('button', { name: /^(tilføj|add)$/i }))
    await expect(await canvas.findByText(/er endnu ikke forbundet|not connected to the rest yet/i)).toBeInTheDocument()
    await expect(await canvas.findByText(/planen begynder i padlocked box|the blueprint begins at padlocked box/i)).toBeInTheDocument()
  },
}

/** An author publishes their blueprint from the Share dialog: after the question, it says it is public and offers to take it back. */
export const PublishBlueprint: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <PlanPage kind="blueprint" planId={plan.id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    window.confirm = () => true
    await barButton(canvas, /^(del|share)$/i)
    await userEvent.click(await canvas.findByRole('button', { name: /^(gør offentlig|make public)$/i }))
    await expect(await canvas.findByRole('button', { name: /^(gør privat|make private)$/i })).toBeInTheDocument()
  },
}

/** One scene of a published blueprint is merged into the scene being edited; the new blocks land at the end. */
export const MergeBlueprintIntoScene: Story = {
  parameters: { mockApi: { delay: 0 } },
  render: () => <WithBlueprint>{(plan) => <ScenePage kind="blueprint" planId={plan.id} sceneId={plan.scenes[0].id} />}</WithBlueprint>,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    // The button is in the tree; it opens the catalogue of blueprints, then the scenes of the one chosen.
    await userEvent.click(await canvas.findByRole('button', { name: /^(\+ flet en plan ind|\+ merge a blueprint in)$/i }))
    const dialog = within(await canvas.findByRole('dialog'))
    const row = (await dialog.findByText('Padlocked box')).closest('li')!
    await userEvent.click(within(row).getByRole('button', { name: /^(vælg|choose)$/i }))
    await userEvent.click((await dialog.findAllByRole('button', { name: /^(flet ind|merge in)$/i }))[0])
    await expect(await canvas.findByText(/flettet ind|merged\. the new content/i)).toBeInTheDocument()
  },
}

function EmptyPictureHuntLoader({ blueprintId, sceneId }: { blueprintId: string; sceneId: string }) {
  const api = useApi()
  const [huntId, setHuntId] = useState<string | null>(null)
  useEffect(() => {
    void (async () => {
      await api.setBlocks({ kind: 'blueprint', id: blueprintId }, sceneId, [
        { id: 'tool', type: 'image', config: { image: { kind: 'none' }, alt: 'The screwdriver' } },
      ])
      setHuntId((await api.createHunt({ title: 'Home hunt', description: null, language: null, blueprintId })).id)
    })()
  }, [api, blueprintId, sceneId])
  return huntId ? <PlanPage kind="hunt" planId={huntId} /> : <Loading />
}

function HuntLoader({ blueprintId }: { blueprintId: string }) {
  const api = useApi()
  const [huntId, setHuntId] = useState<string | null>(null)
  useEffect(() => {
    void api.createHunt({ title: 'Home hunt', description: null, language: null, blueprintId }).then(async (hunt) => {
      await api.startSession(hunt.id)
      setHuntId(hunt.id)
    })
  }, [api, blueprintId])
  return huntId ? <PlanPage kind="hunt" planId={huntId} /> : <Loading />
}
