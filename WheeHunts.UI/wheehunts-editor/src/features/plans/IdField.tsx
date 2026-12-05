import { useState } from 'react'
import { TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'

interface Props {
  value: string
  /** The ids already taken by others of the same kind. */
  others: string[]
  /** Called with a new id once it is complete and free. */
  onCommit: (id: string) => void
}

/**
 * The id that rules use for a role or an item. Changing it breaks the rules that use the old one, so a change only
 * counts when you leave the box (or press Enter) and only when the id is not empty and not taken. Until then it is
 * only what is typed, which keeps the thing being edited from changing underneath you halfway through a word.
 */
export function IdField({ value, others, onCommit }: Props) {
  const t = useT()
  const [text, setText] = useState(value)
  const problem = text.trim() === '' ? 'definition.id.required' : others.includes(text) ? 'definition.id.duplicate' : null

  const commit = () => {
    if (problem) setText(value) // a half-finished id is not kept
    else if (text !== value) onCommit(text)
  }

  return (
    <div className="flex flex-col gap-1">
      <TextInput
        label={t('definition.id')}
        value={text}
        maxLength={64}
        aria-invalid={problem !== null}
        onChange={(e) => setText(e.target.value)}
        onBlur={commit}
        onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); commit() } }}
      />
      {problem && <p role="status" className="text-xs text-red-700">{t(problem)}</p>}
    </div>
  )
}
