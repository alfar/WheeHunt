import type { CharacterDefinition } from '../../api/types'
import { Select, TextInput } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { AttributesField } from './AttributesField'
import { IdField } from './IdField'

interface Props {
  role: CharacterDefinition
  onChange: (role: CharacterDefinition) => void
  /** The scenes of the plan, for choosing where the role starts. */
  scenes: { id: string; title: string }[]
  /** The ids of the other roles. */
  otherIds: string[]
  /** Puts the cursor in the name when the fields appear, for a role that was just made. */
  autoFocusName?: boolean
}

/**
 * What can be said about a role: its name, the id rules use, the scene it starts in (a role that starts in a scene
 * cannot be picked when the game starts) and its attributes, the key/value pairs that rules test.
 */
export function RoleFields({ role, onChange, scenes, otherIds, autoFocusName }: Props) {
  const t = useT()
  const withAttributes = (attributes: CharacterDefinition['attributes']) => {
    const { attributes: _removed, ...rest } = role
    return attributes ? { ...rest, attributes } : rest
  }

  return (
    <div className="flex flex-col gap-3">
      <div data-tour="panel-role-name" className="flex flex-wrap items-start gap-3">
        <div className="min-w-48 flex-1">
          <TextInput label={t('character.name')} value={role.name} maxLength={50} autoFocus={autoFocusName} onChange={(e) => onChange({ ...role, name: e.target.value })} />
        </div>
        <div className="w-44">
          <IdField key={role.id} value={role.id} others={otherIds} onCommit={(id) => onChange({ ...role, id })} />
        </div>
      </div>

      <Select
        data-tour="panel-role-start"
        label={t('character.startScene')}
        value={role.startScene ?? ''}
        onChange={(e) => {
          const { startScene: _removed, ...rest } = role
          onChange(e.target.value === '' ? rest : { ...rest, startScene: e.target.value })
        }}
      >
        <option value="">{t('character.startScene.none')}</option>
        {/* A scene that is no longer in the plan stays visible so it can be seen and changed. */}
        {role.startScene && !scenes.some((s) => s.id === role.startScene) && (
          <option value={role.startScene}>{t('character.startScene.gone')}</option>
        )}
        {scenes.map((s) => <option key={s.id} value={s.id}>{s.title || t('common.untitled')}</option>)}
      </Select>

      <div data-tour="panel-role-attributes">
        <AttributesField key={role.id} value={role.attributes} onChange={(attributes) => onChange(withAttributes(attributes))} />
      </div>
    </div>
  )
}
