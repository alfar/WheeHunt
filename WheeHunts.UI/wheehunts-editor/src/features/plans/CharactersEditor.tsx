import { useState } from 'react'
import type { ApiError } from '../../api/ApiError'
import type { CharacterDefinition } from '../../api/types'
import { Button, Card, ErrorBanner, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { AttributesField } from './AttributesField'

interface Props {
  characters: CharacterDefinition[]
  onChange: (characters: CharacterDefinition[]) => void
  /** A save error; one whose path points at a character (`$[1].id`) shows on that character. */
  error?: ApiError | null
}

export const newCharacter = (): CharacterDefinition => ({ id: `role-${crypto.randomUUID().slice(0, 8)}`, name: '' })

const uid = () => crypto.randomUUID()

/**
 * The roles players can take. With none, everyone plays the same implicit team. The id is what rules refer to, so
 * it is shown and can be changed, but changing it breaks rules that use it. Each role has attributes, the key/value
 * pairs that rules test (role = thief).
 */
export function CharactersEditor({ characters, onChange, error }: Props) {
  const t = useT()
  // A card keeps its attribute rows while it is on screen, so it needs a key that survives edits and deletes.
  const [keys, setKeys] = useState(() => characters.map(uid))
  const keyOf = (index: number) => keys[index] ?? `index-${index}`

  const replace = (index: number, next: CharacterDefinition) => onChange(characters.map((c, i) => (i === index ? next : c)))
  const withAttributes = (character: CharacterDefinition, attributes: CharacterDefinition['attributes']) => {
    const { attributes: _removed, ...rest } = character
    return attributes ? { ...rest, attributes } : rest
  }

  return (
    <div className="flex flex-col gap-3">
      {characters.length === 0 && <p className="text-sm text-slate-500">{t('characters.none')}</p>}
      {characters.map((character, index) => (
        <Card key={keyOf(index)} className="flex flex-col gap-3">
          <div className="flex items-end gap-3">
            <div className="flex-1">
              <TextInput label={t('character.name')} value={character.name} maxLength={50} onChange={(e) => replace(index, { ...character, name: e.target.value })} />
            </div>
            <div className="w-40">
              <TextInput label={t('definition.id')} value={character.id} maxLength={64} onChange={(e) => replace(index, { ...character, id: e.target.value })} />
            </div>
            <Button
              variant="ghost"
              onClick={() => {
                setKeys(keys.filter((_, i) => i !== index))
                onChange(characters.filter((_, i) => i !== index))
              }}
              aria-label={t('common.delete')}
            >
              ✕
            </Button>
          </div>
          <AttributesField value={character.attributes} onChange={(attributes) => replace(index, withAttributes(character, attributes))} />
          {error?.blockIndex === index && <ErrorBanner error={error} />}
        </Card>
      ))}
      {error && error.blockIndex === null && <ErrorBanner error={error} />}
      <div>
        <Button
          onClick={() => {
            setKeys([...keys, uid()])
            onChange([...characters, newCharacter()])
          }}
        >
          + {t('characters.add')}
        </Button>
      </div>
    </div>
  )
}
