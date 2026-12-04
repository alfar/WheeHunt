import type { ComponentType } from 'react'
import { useT } from '../i18n/I18n'
import { CodeWordBlock } from './CodeWordBlock'
import { ColourMatchBlock } from './ColourMatchBlock'
import { HintCardBlock } from './HintCardBlock'
import type { AttemptResult } from '../api/types'
import { ImageBlock } from './ImageBlock'
import { BoxBlock, ColumnsBlock, DividerBlock } from './LayoutBlocks'
import { MorseLampBlock } from './MorseLampBlock'
import { SequenceMemoryBlock } from './SequenceMemoryBlock'
import { CharacterPickerBlock, CurrentCharacterBlock, InventoryBlock, RoomItemsBlock } from './StatusBlocks'
import { TextBlock } from './TextBlock'
import type { BlockProps } from './types'
import { WireCutBlock } from './WireCutBlock'

// One component per block type id. Types the app does not know yet fall back to a polite notice, so a newer
// plan never breaks an older phone: the rest of the scene still shows.
const blocks: Record<string, ComponentType<BlockProps>> = {
  text: TextBlock,
  image: ImageBlock,
  'hint-card': HintCardBlock,
  'code-word': CodeWordBlock,
  'morse-lamp': MorseLampBlock,
  'sequence-memory': SequenceMemoryBlock,
  'wire-cut': WireCutBlock,
  'colour-match': ColourMatchBlock,
  box: BoxBlock,
  columns: ColumnsBlock,
  divider: DividerBlock,
  'current-character': CurrentCharacterBlock,
  'character-picker': CharacterPickerBlock,
  inventory: InventoryBlock,
  'room-items': RoomItemsBlock,
}

interface RendererProps extends Omit<BlockProps, 'areas'> {
  /** Sends an attempt for a block inside a container, by block id. */
  attemptChild?: (blockId: string, input: unknown) => Promise<AttemptResult | null>
}

/** Draws a block, and the blocks inside it when it is a container. */
export function BlockRenderer({ attemptChild, ...props }: RendererProps) {
  const t = useT()
  const Block = blocks[props.block.type]
  if (!Block) return <p className="rounded-lg bg-slate-100 p-3 text-sm text-slate-600">{t('block.unsupported')}</p>

  const areas = props.block.children
    ? Object.fromEntries(Object.entries(props.block.children).map(([area, list]) => [
        area,
        list.map((child) => (
          <BlockRenderer
            key={child.id}
            block={child}
            onAttempt={(input) => attemptChild?.(child.id, input) ?? Promise.resolve(null)}
            attemptChild={attemptChild}
          />
        )),
      ]))
    : undefined
  return <Block {...props} areas={areas} />
}
