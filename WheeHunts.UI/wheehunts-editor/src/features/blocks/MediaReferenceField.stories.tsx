import { useState } from 'react'
import type { Meta, StoryObj } from '@storybook/react-vite'
import type { MediaReference } from '../../api/types'
import { MediaReferenceField } from './MediaReferenceField'

const meta = { title: 'Blocks/MediaReferenceField', component: MediaReferenceField } satisfies Meta<typeof MediaReferenceField>
export default meta
type Story = StoryObj<typeof meta>

/** Keeps the value in the story so you can switch kind, upload a file (the mock keeps it in the browser) and pick a cell. */
function Stateful({ initial, optional }: { initial: MediaReference | undefined; optional?: boolean }) {
  const [value, setValue] = useState(initial)
  return (
    <div className="max-w-md">
      <MediaReferenceField label="Picture" value={value} onChange={setValue} optional={optional} />
      <pre className="mt-3 overflow-x-auto rounded bg-slate-100 p-2 text-xs">{JSON.stringify(value, null, 2)}</pre>
    </div>
  )
}

export const NothingYet: Story = { args: { label: 'Picture', value: undefined, onChange: () => {} }, render: () => <Stateful initial={undefined} optional /> }

export const Upload: Story = { args: { label: 'Picture', value: undefined, onChange: () => {} }, render: () => <Stateful initial={{ kind: 'asset', mediaId: '' }} /> }

export const Address: Story = {
  args: { label: 'Picture', value: undefined, onChange: () => {} },
  render: () => <Stateful initial={{ kind: 'url', url: 'https://placehold.co/600x300' }} />,
}

/** Nothing chosen yet: a hunt lists it as still to do, a blueprint does not mind. */
export const Empty: Story = {
  args: { label: 'Picture', value: undefined, onChange: () => {} },
  render: () => <Stateful initial={{ kind: 'none' }} />,
}

/** Click a cell of the sheet to choose it. The sheet here is the mock's placeholder, four coloured quarters. */
export const SpriteCell: Story = {
  args: { label: 'Picture', value: undefined, onChange: () => {} },
  render: () => <Stateful initial={{ kind: 'sprite', sheet: { kind: 'asset', mediaId: 'sheet' }, columns: 2, rows: 2, index: 1 }} />,
}
