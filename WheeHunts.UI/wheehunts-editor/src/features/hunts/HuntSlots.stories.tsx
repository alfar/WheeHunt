import type { Meta, StoryObj } from '@storybook/react-vite'
import { expect, fn, userEvent, within } from 'storybook/test'
import { ApiError } from '../../api/ApiError'
import { placeholderImage } from '../../api/mockApi'
import { HuntSlots } from './HuntSlots'

const meta = { title: 'Hunt/HuntSlots', component: HuntSlots } satisfies Meta<typeof HuntSlots>
export default meta
type Story = StoryObj<typeof meta>

const base = { photoUrl: () => placeholderImage, onUpload: fn(), onClear: fn() }

export const SomeWithPhotosSomeWithout: Story = {
  args: { ...base, slots: [{ slot: 'toolbox', mediaId: 'm1' }, { slot: 'screwdriver', mediaId: null }] },
}

export const NoSlots: Story = { args: { ...base, slots: [] } }

export const AllWithPhotos: Story = {
  args: { ...base, slots: [{ slot: 'toolbox', mediaId: 'm1' }, { slot: 'screwdriver', mediaId: 'm2' }] },
}

/** One photo is being saved: its row says so and nothing else can be changed meanwhile. */
export const SavingOne: Story = {
  args: { ...base, busySlot: 'screwdriver', slots: [{ slot: 'toolbox', mediaId: 'm1' }, { slot: 'screwdriver', mediaId: null }] },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByLabelText(/vælg et foto til "toolbox"|choose a photo for "toolbox"/i)).toBeDisabled()
    await expect(canvas.getByRole('button', { name: /fjern fotoet|remove the photo/i })).toBeDisabled()
  },
}

export const ServerRefusedThePhoto: Story = {
  args: {
    ...base,
    slots: [{ slot: 'screwdriver', mediaId: null }],
    error: new ApiError(400, 'hunt.slot.photo-unavailable', 'That photo does not exist or is not yours.'),
  },
}

/** Choosing a file reports which slot it is for, and a file can be chosen again after it was removed. */
export const ChoosingAndRemovingAPhoto: Story = {
  args: { ...base, onUpload: fn(), onClear: fn(), slots: [{ slot: 'toolbox', mediaId: 'm1' }, { slot: 'screwdriver', mediaId: null }] },
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement)
    const file = new File(['x'], 'screwdriver.png', { type: 'image/png' })

    await userEvent.upload(canvas.getByLabelText(/vælg et foto til "screwdriver"|choose a photo for "screwdriver"/i), file)
    await expect(args.onUpload).toHaveBeenCalledWith('screwdriver', file)

    await userEvent.click(canvas.getByRole('button', { name: /fjern fotoet|remove the photo/i }))
    await expect(args.onClear).toHaveBeenCalledWith('toolbox')
    await expect(canvas.getAllByRole('button', { name: /fjern fotoet|remove the photo/i })).toHaveLength(1) // only the slot with a photo
  },
}

/** A photo shows with a description of what it is, and a slot without one says so. */
export const PhotosAreDescribed: Story = {
  args: { ...base, slots: [{ slot: 'toolbox', mediaId: 'm1' }, { slot: 'screwdriver', mediaId: null }] },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement)
    await expect(canvas.getByRole('img', { name: /foto af toolbox|photo of toolbox/i })).toBeInTheDocument()
    await expect(canvas.getByText(/intet foto|no photo/i)).toBeInTheDocument()
  },
}
