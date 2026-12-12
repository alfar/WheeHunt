import type { BlueprintDetails } from '../../api/types'
import type { Translate } from '../../i18n/I18n'

/** One line about a blueprint: ages, preparation time and what it needs (the optional ones marked). Empty when it says nothing. */
export function detailsFacts(t: Translate, details: BlueprintDetails, names: ReadonlyMap<string, string>): string {
  const name = (id: string) => names.get(id) ?? id
  const age = details.ageMin !== null && details.ageMax !== null
    ? t('details.age', { min: details.ageMin, max: details.ageMax })
    : details.ageMin !== null ? t('details.ageFrom', { min: details.ageMin }) : null
  const needs = [...details.materials]
    // Materials before tools, each in the order given.
    .sort((a, b) => Number(a.kind === 'tool') - Number(b.kind === 'tool'))
    .map((m) => (m.optional ? t('details.optional', { name: name(m.id) }) : name(m.id)))
  return [
    age,
    details.prepMinutes !== null ? t('details.prep', { minutes: details.prepMinutes }) : null,
    needs.length > 0 ? t('details.needs', { list: needs.join(', ') }) : null,
  ].filter(Boolean).join(' · ')
}
