import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import type { RuleSet } from '../../api/types'
import type { PlanRefs } from './refs'
import { RulesEditor } from './RulesEditor'

const meta = { title: 'Rules/RulesEditor', component: RulesEditor } satisfies Meta<typeof RulesEditor>
export default meta
type Story = StoryObj<typeof meta>

const refs: PlanRefs = {
  scenes: [{ id: 'hall', title: 'Hallen' }, { id: 'box', title: 'Kassen' }],
  puzzles: [
    { id: 'gate', sceneId: 'hall', sceneTitle: 'Hallen', typeLabel: 'block.type.code-word', hint: 'Which word?', type: 'code-word' },
    { id: 'wires', sceneId: 'box', sceneTitle: 'Kassen', typeLabel: 'block.type.wire-cut', hint: '', type: 'wire-cut' },
  ],
  items: [{ id: 'key', name: 'Key' }, { id: 'rope', name: 'Rope' }],
  roles: [],
}

const solvedGate: RuleSet = {
  interactions: [
    {
      id: 'open-door',
      on: { type: 'puzzleSolved', puzzle: 'gate' },
      effects: [
        { type: 'reveal', kind: 'text', content: 'The door opens.' },
        { type: 'createItem', item: 'key' },
        { type: 'setState', ref: { scope: 'hunt', name: 'door-open' }, value: true },
      ],
    },
    {
      id: 'use-key',
      on: { type: 'itemUsed', item: 'key', on: { scene: 'hall' } },
      when: { type: 'state', ref: { scope: 'puzzle', id: 'gate', name: 'solved' }, value: true },
      effects: [{ type: 'consumeItem', item: 'key' }, { type: 'reveal', kind: 'letter', content: 'K' }],
    },
  ],
}

/** Holds the rules like the plan page does, and prints them so a story can check what would be saved. */
function Controlled({ initial, error }: { initial: RuleSet; error?: ApiError }) {
  const [rules, setRules] = useState(initial)
  return (
    <>
      <RulesEditor rules={rules} onChange={setRules} refs={refs} flags={['door-open']} error={error} />
      <pre data-testid="saved" className="mt-4 text-xs">{JSON.stringify(rules)}</pre>
    </>
  )
}

const saved = (canvas: ReturnType<typeof within>) => canvas.getByTestId('saved').textContent ?? ''

const args = { rules: {}, onChange: () => {}, refs }

export const NoRulesYet: Story = { args, render: () => <Controlled initial={{}} /> }

export const SimpleRules: Story = {
  args,
  render: () => <Controlled initial={solvedGate} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getAllByRole('heading', { name: /regel|rule/i, level: 3 })).toHaveLength(2)
    // The second rule's condition came back as a puzzle picker, not as JSON.
    await expect(canvas.getAllByText(/opgavens id|puzzle id/i).length).toBeGreaterThan(0)
  },
}

/** A rule with a timer, or with "otherwise" effects, is kept exactly as it is and is only edited as JSON. */
export const ARuleTheSimpleViewCannotShow: Story = {
  args,
  render: () => (
    <Controlled initial={{
      interactions: [
        { id: 'later', on: { type: 'timeEvent', name: 'noon' }, effects: [] },
        { id: 'cooldown', on: { type: 'sceneOpened' }, effects: [], otherwise: [{ type: 'reveal', kind: 'text', content: 'Come back later' }] },
      ],
    }} />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getAllByText(/avanceret|advanced/i, { selector: 'p' })).toHaveLength(2)
    await expect(saved(canvas)).toContain('Come back later')
  },
}

/** A new rule is built from pickers: choose the scene, the puzzle in it is chosen for you when it is the only one. */
export const BuildingARule: Story = {
  args,
  render: () => <Controlled initial={{}} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en regel|add a rule/i }))

    await userEvent.selectOptions(canvas.getByLabelText(/^(scene)$/i), 'hall')
    await expect(saved(canvas)).toContain('"puzzle":"gate"')

    await userEvent.click(canvas.getByRole('button', { name: /tilføj noget, der sker|add something that happens/i }))
    await userEvent.type(canvas.getByLabelText(/^(besked|message)$/i), 'Well done')
    await expect(saved(canvas)).toContain('"content":"Well done"')
  },
}

/** "A code is typed" can answer one particular code, wrong or right. */
export const AnswerAParticularCode: Story = {
  args,
  render: () => <Controlled initial={{}} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en regel|add a rule/i }))
    await userEvent.selectOptions(canvas.getByLabelText(/^(når|when)$/i), 'codeEntered')
    await userEvent.type(canvas.getByLabelText(/kun denne kode|only this code/i), 'juleaften')

    await expect(saved(canvas)).toContain('"type":"codeEntered"')
    await expect(saved(canvas)).toContain('"code":"juleaften"')
  },
}

/** Only a few conditions fit the builder; "only if" uses the same one as a locked connection. */
export const OnlyIfAPuzzleIsSolved: Story = {
  args,
  render: () => <Controlled initial={{ interactions: [{ id: 'r', on: { type: 'sceneOpened', scene: 'box' }, effects: [] }] }} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /tilføj en betingelse|add a condition/i }))
    // Both pickers read "Scene": the trigger's own is first, the condition's is last.
    const scenes = canvas.getAllByLabelText(/^(scene)$/i)
    await userEvent.selectOptions(scenes[scenes.length - 1], 'box')

    await expect(saved(canvas)).toContain('"when":{"type":"state","ref":{"scope":"puzzle","id":"wires","name":"solved"},"value":true}')
  },
}

/** The advanced view is the whole rule set as JSON; broken JSON is reported and not used. */
export const AdvancedView: Story = {
  args,
  render: () => <Controlled initial={solvedGate} />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await userEvent.click(canvas.getByRole('button', { name: /avanceret|advanced/i }))
    const box = canvas.getByLabelText(/regler \(json\)|rules \(json\)/i) as HTMLTextAreaElement
    await expect(box.value).toContain('open-door')

    const before = saved(canvas)
    await userEvent.type(box, '{{')
    await expect(canvas.getByRole('alert')).toHaveTextContent(/json/i)
    await expect(saved(canvas)).toBe(before)

    await userEvent.click(canvas.getByRole('button', { name: /simpel|simple/i }))
    await expect(canvas.getByRole('alert')).toHaveTextContent(/ret json|fix the json/i)
  },
}

/** The server says which rule it could not read, and the message shows on that rule. */
export const ServerRejectedARule: Story = {
  args,
  render: () => (
    <Controlled
      initial={{ interactions: [{ id: 'a', on: { type: 'puzzleSolved' }, effects: [] }, { id: 'b', on: { type: 'itemUsed', item: '' }, effects: [] }] }}
      error={new ApiError(400, 'rules.invalid-value', 'Expected a non-empty string.', { path: '$.interactions[1].on.item' })}
    />
  ),
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByRole('alert')).toHaveTextContent(/non-empty/i)
  },
}
