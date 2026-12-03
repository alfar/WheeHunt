import type { ReactNode } from 'react'
import type { ApiError } from '../../api/ApiError'
import { Button, Card, ErrorBanner } from '../../components/ui'
import { useT } from '../../i18n/I18n'
import { blockTypes, findBlockType } from '../blocks/blockTypes'
import { ConfigForm } from '../blocks/ConfigForm'

/** What a scene's blocks and a scene's setup blocks have in common. */
export interface BlockLike {
  id: string
  type: string
  config: Record<string, unknown>
}

interface Props<T extends BlockLike> {
  items: T[]
  onChange: (items: T[]) => void
  /** The block types that can be added. */
  allowedTypes: string[]
  create: (type: string) => T
  /** More controls for one item, such as the section of a setup block. */
  extra?: (item: T, replace: (item: T) => void) => ReactNode
  /** Shown when the list is empty. */
  emptyText?: string
  /** A save error; when its path points at an item (`$[1].text`), the message shows on that item. */
  error?: ApiError | null
}

/** Adds, edits, reorders and removes blocks. Shared by a scene's player blocks and its setup blocks. */
export function BlockListEditor<T extends BlockLike>({ items, onChange, allowedTypes, create, extra, emptyText, error }: Props<T>) {
  const t = useT()

  const replace = (index: number, item: T) => onChange(items.map((b, i) => (i === index ? item : b)))
  const remove = (index: number) => onChange(items.filter((_, i) => i !== index))
  const move = (index: number, by: -1 | 1) => {
    const target = index + by
    if (target < 0 || target >= items.length) return
    const next = [...items]
    ;[next[index], next[target]] = [next[target], next[index]]
    onChange(next)
  }

  return (
    <div className="flex flex-col gap-3">
      {items.length === 0 && <p className="text-sm text-slate-500">{emptyText ?? t('scene.noBlocks')}</p>}

      {items.map((item, index) => {
        const info = findBlockType(item.type)
        return (
          <Card key={item.id} className="flex flex-col gap-3">
            <div className="flex items-center justify-between">
              <span className="text-sm font-semibold text-slate-700">
                {info ? t(info.label) : item.type}
                {info?.interactive && <span className="ml-2 rounded bg-teal-50 px-1.5 py-0.5 text-xs font-medium text-teal-800">{t('block.puzzle')}</span>}
              </span>
              <div className="flex gap-1">
                <Button variant="ghost" onClick={() => move(index, -1)} disabled={index === 0} aria-label={t('common.moveUp')}>↑</Button>
                <Button variant="ghost" onClick={() => move(index, 1)} disabled={index === items.length - 1} aria-label={t('common.moveDown')}>↓</Button>
                <Button variant="ghost" onClick={() => remove(index)} aria-label={t('common.delete')}>✕</Button>
              </div>
            </div>

            {extra?.(item, (next) => replace(index, next))}

            {info
              ? <ConfigForm fields={info.fields} config={item.config} onChange={(config) => replace(index, { ...item, config })} />
              : <p className="rounded bg-slate-50 p-2 text-sm text-slate-600">{t('block.unknown', { type: item.type })}</p>}

            {error?.blockIndex === index && <ErrorBanner error={error} />}
          </Card>
        )
      })}

      <div className="flex flex-wrap gap-2">
        {blockTypes.filter((b) => allowedTypes.includes(b.type)).map((b) => (
          <Button key={b.type} onClick={() => onChange([...items, create(b.type)])}>+ {t(b.label)}</Button>
        ))}
      </div>
    </div>
  )
}
