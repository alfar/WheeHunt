import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import { Button, ErrorBanner, TextArea, TextInput } from '../../components/ui'
import { Dialog } from '../../components/Dialog'
import { useT } from '../../i18n/I18n'

interface Props {
  open: boolean
  onClose: () => void
  /** Makes the scene. The description is null when it was left empty. */
  onCreate: (name: string, description: string | null) => void
  busy?: boolean
  /** The server's answer to the last try, for example a name that is too long. */
  error?: ApiError | null
}

/** The form for a new scene: a name, and a note about it if you want one. Enter in the name box creates it. */
export function NewSceneDialog({ open, onClose, onCreate, busy, error }: Props) {
  const t = useT()
  return (
    <Dialog open={open} onClose={onClose} title={t('scene.new')}>
      <Form onClose={onClose} onCreate={onCreate} busy={busy} error={error} />
    </Dialog>
  )
}

// Its own component, so the fields start empty each time the dialog opens (the dialog only renders it while open).
function Form({ onClose, onCreate, busy, error }: Omit<Props, 'open'>) {
  const t = useT()
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const ready = name.trim() !== ''

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault()
        if (ready && !busy) onCreate(name.trim(), description.trim() === '' ? null : description.trim())
      }}
    >
      <TextInput label={t('scene.new.name')} value={name} onChange={(e) => setName(e.target.value)} autoComplete="off" autoFocus />
      <TextArea label={t('scene.new.description')} hint={t('scene.new.description.help')} rows={3} value={description} onChange={(e) => setDescription(e.target.value)} />
      {error && <ErrorBanner error={error} />}
      <div className="flex justify-end gap-2">
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button type="submit" variant="primary" disabled={busy || !ready}>{t('scene.new.create')}</Button>
      </div>
    </form>
  )
}
