import type { ApiError } from '../../api/ApiError'
import type { Block, TextBlockConfig } from '../../api/types'
import { Button, Card, ErrorBanner, Select, TextArea } from '../../components/ui'
import { useT } from '../../i18n/I18n'

export function newTextBlock(): Block {
  // Block ids are unique across the plan and only use letters, digits, "-" and "_".
  const config: TextBlockConfig = { text: '', style: 'body' }
  return { id: `text-${crypto.randomUUID().slice(0, 8)}`, type: 'text', config: { ...config } }
}

interface Props {
  blocks: Block[]
  onChange: (blocks: Block[]) => void
  /** A save error; when its path points at a block (`$[1].text`), the message shows on that block. */
  error?: ApiError | null
}

export function BlockListEditor({ blocks, onChange, error }: Props) {
  const t = useT()

  const replace = (index: number, block: Block) => onChange(blocks.map((b, i) => (i === index ? block : b)))
  const remove = (index: number) => onChange(blocks.filter((_, i) => i !== index))
  const move = (index: number, by: -1 | 1) => {
    const target = index + by
    if (target < 0 || target >= blocks.length) return
    const next = [...blocks]
    ;[next[index], next[target]] = [next[target], next[index]]
    onChange(next)
  }

  return (
    <div className="flex flex-col gap-3">
      {blocks.length === 0 && <p className="text-sm text-slate-500">{t('scene.noBlocks')}</p>}

      {blocks.map((block, index) => (
        <Card key={block.id} className="flex flex-col gap-3">
          <div className="flex items-center justify-between">
            <span className="text-sm font-semibold text-slate-700">{block.type === 'text' ? t('block.text') : block.type}</span>
            <div className="flex gap-1">
              <Button variant="ghost" onClick={() => move(index, -1)} disabled={index === 0} aria-label={t('common.moveUp')}>↑</Button>
              <Button variant="ghost" onClick={() => move(index, 1)} disabled={index === blocks.length - 1} aria-label={t('common.moveDown')}>↓</Button>
              <Button variant="ghost" onClick={() => remove(index)} aria-label={t('common.delete')}>✕</Button>
            </div>
          </div>

          {block.type === 'text'
            ? <TextBlockForm block={block} onChange={(b) => replace(index, b)} />
            : <p className="rounded bg-slate-50 p-2 text-sm text-slate-600">{t('block.unknown', { type: block.type })}</p>}

          {error?.blockIndex === index && <ErrorBanner error={error} />}
        </Card>
      ))}

      <div>
        <Button onClick={() => onChange([...blocks, newTextBlock()])}>+ {t('scene.addText')}</Button>
      </div>
    </div>
  )
}

function TextBlockForm({ block, onChange }: { block: Block; onChange: (block: Block) => void }) {
  const t = useT()
  const config = block.config as unknown as TextBlockConfig
  const set = (patch: Partial<TextBlockConfig>) => onChange({ ...block, config: { ...block.config, ...patch } })

  return (
    <div className="flex flex-col gap-3">
      <TextArea label={t('block.text')} value={config.text ?? ''} onChange={(e) => set({ text: e.target.value })} />
      <Select label={t('block.style')} value={config.style ?? 'body'} onChange={(e) => set({ style: e.target.value as TextBlockConfig['style'] })}>
        <option value="body">{t('block.style.body')}</option>
        <option value="heading">{t('block.style.heading')}</option>
        <option value="hint">{t('block.style.hint')}</option>
      </Select>
    </div>
  )
}
