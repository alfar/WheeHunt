import { useEffect, useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { useApi } from '../../api/ApiContext'
import type { Blueprint } from '../../api/types'
import { Loading } from '../../components/ui'
import { useDefinitions, type Definitions } from '../plans/useDefinitions'
import { FlowSection } from './FlowSection'
import type { Selection } from './SceneGraph'

// The whole section running against the in-memory server, as it does on the plan page: the page loads the plan
// again after every change.

const meta = { title: 'Flow/FlowSection', component: FlowSection, parameters: { mockApi: { delay: 0 } } } satisfies Meta<typeof FlowSection>
export default meta
type Story = StoryObj<typeof meta>

const noDefinitions: Definitions = {
  characters: [], items: [],
  charactersSave: { status: 'saved', error: null, saveNow: async () => {} },
  itemsSave: { status: 'saved', error: null, saveNow: async () => {} },
  addRole: () => '', changeRole: () => {}, removeRole: () => {}, addItem: () => '', changeItem: () => {}, removeItem: () => {}, sceneRemoved: () => {},
}

const noArgs = {
  plan: { kind: 'blueprint' as const, id: '', scenes: [], connections: [], startSceneId: null },
  title: '', rootCaption: '', ruleCount: 0, planPanel: null, rulesPanel: null,
  definitions: noDefinitions,
  onChanged: () => {}, selected: null, onSelect: () => {},
}

function Page({ prepare }: { prepare?: (api: ReturnType<typeof useApi>, plan: Blueprint) => Promise<void> }) {
  const api = useApi()
  const [plan, setPlan] = useState<Blueprint | null>(null)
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

  return plan ? <Workspace plan={plan} onChanged={() => setTick((n) => n + 1)} /> : <Loading />
}

/** Owns the roles and items and the selection, as the plan page does, so a story sees the whole thing work. */
function Workspace({ plan, onChanged }: { plan: Blueprint; onChanged: () => void }) {
  const definitions = useDefinitions(plan)
  const [selected, setSelected] = useState<Selection | null>(null)
  return (
    <div className="h-[44rem]">
      <FlowSection
        plan={plan}
        title={plan.title}
        rootCaption="Blueprint settings"
        definitions={definitions}
        ruleCount={0}
        onChanged={onChanged}
        selected={selected}
        onSelect={setSelected}
        planPanel={<p>Settings of the plan</p>}
        rulesPanel={<p>The rules</p>}
      />
    </div>
  )
}

/** The edge of the graph for a connection, by the titles of its scenes: the picture's own way to choose it. */
const edge = (canvas: ReturnType<typeof within>, from: string, to: string) =>
  canvas.findByRole('button', { name: new RegExp(`(forbindelse fra|connection from) ${from} (til|to) ${to}`, 'i') })

/** The "New scene" button of the map. The tree has a "+" of the same name, so it is looked for in the map's own region. */
const newSceneButton = async (canvas: ReturnType<typeof within>) =>
  within(await canvas.findByRole('region', { name: /^(scenekort|scene map)$/i })).getByRole('button', { name: /^(ny scene|new scene)$/i })

/** A group of the tree on the left, by its name in either language. The tree is always open. */
const outlineGroup = async (canvas: ReturnType<typeof within>, name: RegExp) => within(await canvas.findByRole('region', { name }))

export const WithoutConnections: Story = { args: noArgs, render: () => <Page /> }

export const WithConnections: Story = {
  args: noArgs,
  render: () => (
    <Page prepare={async (api, plan) => {
      const [garden, shed, drawer] = plan.scenes
      await api.connect(plan, garden.id, shed.id, true)
      const locked = await api.connect(plan, shed.id, drawer.id, true)
      await api.updateConnection(plan, locked.id, { enforced: true, unlockWhen: { type: 'hasItem', item: 'key' } })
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

    // The connection is drawn, and its panel opens.
    const drawn = await edge(canvas, 'the garden gate', 'the shed')
    await expect(drawn).toHaveAttribute('aria-pressed', 'true')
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
    await expect(canvas.queryByRole('button', { name: /forbindelse fra|connection from/i })).toBeNull() // nothing was connected
  },
}

/** Locking a connection: enforce it, add a flag condition, save, and the outline shows it as locked. */
export const LockingAConnection: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan, plan.scenes[0].id, plan.scenes[1].id, false) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await edge(canvas, 'the garden gate', 'the shed'))
    await userEvent.click(canvas.getByRole('checkbox'))
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en betingelse|add a condition/i }))
    await userEvent.selectOptions(canvas.getByLabelText(/^(slags|kind)$/i), 'flag')
    await userEvent.type(canvas.getByLabelText(/navn på flag|flag name/i), 'door-open')
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    // The outline now says the connection is locked (the padlock in the picture is only decoration).
    const connections = await outlineGroup(canvas, /^(forbindelser|connections)$/i)
    await expect(await connections.findByRole('button', { name: /the garden gate → the shed.*(låst|locked)/i })).toBeInTheDocument()
    // And the panel shows the condition as it was saved.
    await expect(await canvas.findByDisplayValue('door-open')).toBeInTheDocument()
  },
}

/** The server refuses a condition it does not know (written as JSON), and the message shows next to the box. */
export const ServerRefusesTheCondition: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan, plan.scenes[0].id, plan.scenes[1].id, true) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await edge(canvas, 'the garden gate', 'the shed'))
    await userEvent.click(canvas.getByRole('button', { name: /rediger som json|edit as json/i }))
    await userEvent.type(canvas.getByLabelText(/betingelse for at låse op|unlock condition/i), '{{"type": "weather"}')
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(await canvas.findByRole('alert')).toHaveTextContent(/weather/)
  },
}

/** "New scene" opens a dialog; creating closes it, the scene appears as a box and is selected for editing. */
export const AddingASceneFromTheGraph: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.queryByRole('dialog')).toBeNull() // nothing in the way until it is asked for
    await userEvent.click(await newSceneButton(canvas))

    const dialog = within(await canvas.findByRole('dialog', { name: /ny scene|new scene/i }))
    const create = dialog.getByRole('button', { name: /opret scene|create scene/i })
    await expect(create).toBeDisabled() // it needs a name

    await userEvent.type(dialog.getByLabelText(/^(navn|name)$/i), 'The greenhouse')
    await userEvent.type(dialog.getByLabelText(/beskrivelse \(valgfri\)|description \(optional\)/i), 'Glass and tomatoes.')
    await userEvent.click(create)

    const box = await canvas.findByRole('button', { name: /scene the greenhouse/i })
    await expect(box).toHaveAttribute('aria-pressed', 'true') // selected, so it can be edited straight away
    await expect(canvas.queryByRole('dialog')).toBeNull()
    await expect(canvas.getByLabelText(/^(titel|title)$/i)).toHaveValue('The greenhouse')
    await expect(canvas.getByLabelText(/beskrivelse \(kun for dig\)|description \(for you only\)/i)).toHaveValue('Glass and tomatoes.')
  },
}

/** Cancelling makes nothing, and the next time the dialog opens its fields are empty again. */
export const CancellingCreatesNothing: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const open = await newSceneButton(canvas)
    await userEvent.click(open)
    await userEvent.type(within(await canvas.findByRole('dialog')).getByLabelText(/^(navn|name)$/i), 'Never made')
    await userEvent.click(within(canvas.getByRole('dialog')).getByRole('button', { name: /annuller|cancel/i }))

    await expect(canvas.queryByRole('dialog')).toBeNull()
    await expect(canvas.queryByRole('button', { name: /scene never made/i })).toBeNull()

    await userEvent.click(open)
    await expect(within(await canvas.findByRole('dialog')).getByLabelText(/^(navn|name)$/i)).toHaveValue('')
  },
}

/** The first scene of a new plan is made the same way, and becomes the start. */
export const TheFirstScene: Story = {
  args: noArgs,
  parameters: { mockApi: { delay: 0, blueprints: [{ id: 'empty', kind: 'blueprint', title: 'Empty plan', description: null, language: 'da', startSceneId: null, scenes: [], connections: [], characters: [], items: [], rules: {}, entrySceneId: null, exitSceneId: null, createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z' }] } },
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await newSceneButton(canvas))
    await userEvent.type(within(await canvas.findByRole('dialog')).getByLabelText(/^(navn|name)$/i), 'The start{Enter}')

    await expect(await canvas.findByRole('button', { name: /scene the start \(start\)/i })).toBeInTheDocument()
  },
}

/** A scene's title is edited in its panel and the box in the picture follows. */
export const EditingASceneFromTheGraph: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /scene the shed/i }))
    const title = canvas.getByLabelText(/^(titel|title)$/i)
    await userEvent.clear(title)
    await userEvent.type(title, 'The old shed')
    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))

    await expect(await canvas.findByRole('button', { name: /scene the old shed/i })).toBeInTheDocument()
    await expect(canvas.queryByRole('button', { name: /^scene the shed$/i })).toBeNull()
  },
}

/** "Add a scene after this one" makes the scene and the connection to it in one step, and selects the new scene. */
export const AddingASceneAfterAnother: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /scene the shed/i }))
    await userEvent.type(canvas.getByLabelText(/tilføj en scene efter denne|add a scene after this one/i), 'The pond{Enter}')

    await expect(await edge(canvas, 'the shed', 'the pond')).toBeInTheDocument()
    await expect(await canvas.findByRole('button', { name: /^scene the pond$/i })).toHaveAttribute('aria-pressed', 'true')
  },
}

/** Deleting a scene takes its connections with it and clears the panel. */
export const DeletingASceneFromTheGraph: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan, plan.scenes[0].id, plan.scenes[1].id, true) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await edge(canvas, 'the garden gate', 'the shed')
    await userEvent.click(canvas.getByRole('button', { name: /scene the shed/i }))

    const original = window.confirm
    window.confirm = () => true
    try {
      await userEvent.click(canvas.getByRole('button', { name: /slet scenen|delete this scene/i }))
    } finally {
      window.confirm = original
    }

    await waitForGone(() => canvas.queryByRole('button', { name: /^scene the shed$/i }))
    await expect(canvas.queryByRole('button', { name: /forbindelse fra|connection from/i })).toBeNull() // its connection went too
    await expect(canvas.getByRole('button', { name: /scene the garden gate/i })).toBeInTheDocument()
  },
}

/**
 * The tree is always open and the panel is closed at first. A name in the tree selects that scene in the graph and
 * opens it in the panel; the close button closes the panel again.
 */
export const TheTreeIsAlwaysOpenAndThePanelClosedAtFirst: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const scenes = within(await canvas.findByRole('region', { name: /^(scener|scenes)$/i }))
    await expect(canvas.queryByLabelText(/^(titel|title)$/i)).toBeNull() // nothing is chosen, so there is no panel

    await userEvent.click(scenes.getByRole('button', { name: /the kitchen drawer/i }))

    await expect(canvas.getByLabelText(/^(titel|title)$/i)).toHaveValue('The kitchen drawer')
    await expect(canvas.getByRole('button', { name: /^scene the kitchen drawer$/i })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(canvas.getByRole('button', { name: /luk panelet|close the panel/i }))
    await expect(canvas.queryByLabelText(/^(titel|title)$/i)).toBeNull()
  },
}

/** The root of the tree opens the plan's settings, and the Rules row opens the rules, each in the panel. */
export const TheRootAndTheRulesOpenInThePanel: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /blueprint settings/i }))
    await expect(canvas.getByText('Settings of the plan')).toBeInTheDocument()

    await userEvent.click(canvas.getByRole('button', { name: /^(regler|rules)/i }))
    await expect(canvas.getByText('The rules')).toBeInTheDocument()
    await expect(canvas.queryByText('Settings of the plan')).toBeNull()
  },
}

/** What a scene has tied to it shows under it in the outline, and clicking a connection there selects it in the graph. */
export const TheOutlineShowsWhatHangsUnderAScene: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.connect(plan, plan.scenes[0].id, plan.scenes[1].id, true) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const scenes = within(await canvas.findByRole('region', { name: /^(scener|scenes)$/i }))

    await userEvent.click(scenes.getByRole('button', { name: /(fold|unfold).*the garden gate|the garden gate.*(fold|ud)/i }))
    // The scene's connection to the shed is listed under it, marked as enforced.
    const under = scenes.getAllByRole('button', { name: /the shed.*(håndhævet|enforced)/i })
    await userEvent.click(under[0])

    await expect(canvas.getByRole('checkbox')).toBeChecked() // its panel opened below the graph
  },
}

/** Waits until something is no longer on the page (a deletion goes through the server first). */
async function waitForGone(find: () => HTMLElement | null) {
  for (let tries = 0; tries < 50 && find() !== null; tries++) await new Promise((resolve) => setTimeout(resolve, 20))
  await expect(find()).toBeNull()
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

// ---- Roles and items, edited in the panel like scenes and connections ----

const rolesGroup = /^(roller|roles)$/i
const itemsGroup = /^(ting|items)$/i
const scenesGroup = /^(scener|scenes)$/i
// The first "name" box is the role's own: its attributes have a "name" box too, further down.
const roleName = async (canvas: ReturnType<typeof within>) => (await canvas.findAllByLabelText(/^(navn|name)$/i))[0]
const idField = (canvas: ReturnType<typeof within>) => canvas.getByLabelText(/id \(bruges af regler\)|id \(used by rules\)/i)

/** Runs a step that asks "are you sure?" and answers yes. */
async function sayingYes(step: () => Promise<void>) {
  const original = window.confirm
  window.confirm = () => true
  try { await step() } finally { window.confirm = original }
}

const thiefWithAKey = async (api: ReturnType<typeof useApi>, plan: Blueprint) => {
  await api.setCharacters(plan, [{ id: 'thief', name: 'Thief' }, { id: 'priest', name: 'Priest' }])
  await api.setItems(plan, [{ id: 'key', name: 'Key', start: [{ character: 'thief', count: 2 }] }])
}

/** "+" on the Roles group makes a role and opens it with the cursor in its name; what is typed shows in the outline. */
export const AddingARoleFromTheOutline: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(canvas.getByRole('button', { name: /^(ny rolle|new role)$/i }))

    const name = await roleName(canvas)
    await expect(name).toHaveFocus()
    await userEvent.type(name, 'Thief')

    await expect(await roles.findByRole('button', { name: /^thief$/i })).toBeInTheDocument()
    await expect(canvas.getByRole('heading', { name: 'Thief' })).toBeInTheDocument()
  },
}

/** A role's start scene is chosen in its panel, and the outline then shows the role under that scene. It saves itself. */
export const EditingARoleInThePanel: Story = {
  args: noArgs,
  render: () => <Page prepare={async (api, plan) => { await api.setCharacters(plan, [{ id: 'thief', name: 'Thief' }]) }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(roles.getByRole('button', { name: /^thief$/i }))

    await userEvent.selectOptions(canvas.getByLabelText(/starter i|starts in/i), 'The garden gate')
    const scenes = within(canvas.getByRole('region', { name: scenesGroup }))
    await userEvent.click(scenes.getByRole('button', { name: /(fold|unfold).*the garden gate|the garden gate.*(fold|ud)/i }))
    await expect(scenes.getByRole('button', { name: /^thief$/i })).toBeInTheDocument() // now under the scene it starts in

    await userEvent.click(canvas.getByRole('button', { name: /^(gem|save)$/i }))
    await expect(await canvas.findByText(/^(gemt|saved)$/i)).toBeInTheDocument()
  },
}

/** Changing a role's id keeps the panel on that role and carries the new id into the items that start with it. */
export const ChangingARolesIdCarriesOver: Story = {
  args: noArgs,
  render: () => <Page prepare={thiefWithAKey} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(roles.getByRole('button', { name: /^thief$/i }))

    await userEvent.clear(idField(canvas))
    await userEvent.type(idField(canvas), 'robber{Enter}')
    await expect(canvas.getByRole('heading', { name: 'Thief' })).toBeInTheDocument() // still the same role
    await expect(idField(canvas)).toHaveValue('robber')

    const items = within(canvas.getByRole('region', { name: itemsGroup }))
    await userEvent.click(items.getByRole('button', { name: /^key$/i }))
    await expect(canvas.getByLabelText(/^(sted|place)$/i)).toHaveValue('character:robber')
  },
}

/** An id that is taken is not kept: it says so, and leaving the box puts the old id back. */
export const ADuplicateIdIsNotKept: Story = {
  args: noArgs,
  render: () => <Page prepare={thiefWithAKey} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(roles.getByRole('button', { name: /^thief$/i }))

    await userEvent.clear(idField(canvas))
    await userEvent.type(idField(canvas), 'priest')
    await expect(canvas.getByText(/en anden har allerede dette id|another one already has this id/i)).toBeInTheDocument()
    await userEvent.tab()

    await expect(idField(canvas)).toHaveValue('thief')
    await expect(canvas.queryByText(/allerede dette id|already has this id/i)).toBeNull()
  },
}

/** Deleting a role removes it, and the places where items started with it, instead of leaving them pointing at nothing. */
export const DeletingARoleRemovesItsPlaces: Story = {
  args: noArgs,
  render: () => <Page prepare={thiefWithAKey} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(roles.getByRole('button', { name: /^thief$/i }))
    await sayingYes(() => userEvent.click(canvas.getByRole('button', { name: /slet rollen|delete this role/i })))

    await waitForGone(() => roles.queryByRole('button', { name: /^thief$/i }))
    const items = within(canvas.getByRole('region', { name: itemsGroup }))
    await userEvent.click(items.getByRole('button', { name: /^key$/i }))
    await expect(canvas.getByText(/ikke placeret|not placed/i)).toBeInTheDocument()
  },
}

/** A role's items hang under it in the Roles group, even when the role starts in no scene. */
export const ARoleListsTheItemsItCarries: Story = {
  args: noArgs,
  render: () => <Page prepare={thiefWithAKey} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    const roles = await outlineGroup(canvas, rolesGroup)
    await expect(roles.queryByRole('button', { name: /key/i })).toBeNull() // folded

    await userEvent.click(roles.getByRole('button', { name: /(fold|unfold).*thief|thief.*(fold|ud)/i }))

    await expect(roles.getByRole('button', { name: /key.*×2/i })).toBeInTheDocument()
    await expect(roles.getAllByRole('button', { name: /^priest$/i })).toHaveLength(1) // the priest carries nothing: no fold button
  },
}

/** "+" on the Items group makes an item; it is given a place in its panel, and the outline shows it under that scene. */
export const AddingAnItemAndPlacingIt: Story = {
  args: noArgs,
  render: () => <Page />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await outlineGroup(canvas, itemsGroup)
    await userEvent.click(canvas.getByRole('button', { name: /^(ny ting|new item)$/i }))

    const name = (await canvas.findAllByLabelText(/^(navn|name)$/i))[0]
    await expect(name).toHaveFocus()
    await userEvent.type(name, 'Rope')
    await userEvent.click(canvas.getByRole('button', { name: /tilføj et startsted|add a starting place/i }))

    const scenes = within(canvas.getByRole('region', { name: scenesGroup }))
    await userEvent.click(scenes.getByRole('button', { name: /(fold|unfold).*the garden gate|the garden gate.*(fold|ud)/i }))
    await expect(scenes.getByRole('button', { name: /^rope$/i })).toBeInTheDocument() // on the floor of the first scene
  },
}

/** Deleting a scene also unplaces the roles and items that started in it, so nothing refers to a scene that is gone. */
export const DeletingASceneUnplacesRolesAndItems: Story = {
  args: noArgs,
  render: () => (
    <Page prepare={async (api, plan) => {
      await api.setCharacters(plan, [{ id: 'thief', name: 'Thief', startScene: plan.scenes[1].id }])
      await api.setItems(plan, [{ id: 'key', name: 'Key', start: [{ scene: plan.scenes[1].id, count: 1 }] }])
    }} />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(await canvas.findByRole('button', { name: /^scene the shed$/i }))
    await sayingYes(() => userEvent.click(canvas.getByRole('button', { name: /slet scenen|delete this scene/i })))
    await waitForGone(() => canvas.queryByRole('button', { name: /^scene the shed$/i }))

    const roles = await outlineGroup(canvas, rolesGroup)
    await userEvent.click(roles.getByRole('button', { name: /^thief$/i }))
    await expect(canvas.getByLabelText(/starter i|starts in/i)).toHaveValue('') // starts nowhere now

    const items = within(canvas.getByRole('region', { name: itemsGroup }))
    await userEvent.click(items.getByRole('button', { name: /^key$/i }))
    await expect(canvas.getByText(/ikke placeret|not placed/i)).toBeInTheDocument()
  },
}
