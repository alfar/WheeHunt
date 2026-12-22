import type { ComponentType, ReactNode } from 'react'
import { useT } from './i18n/I18n'
import { ButtonBlock } from './ButtonBlock'
import { ChessDiagramBlock } from './ChessDiagramBlock'
import { CipherBlock } from './CipherBlock'
import { CodeWordBlock } from './CodeWordBlock'
import { ColourMatchBlock } from './ColourMatchBlock'
import { DragMatchBlock } from './DragMatchBlock'
import { HintCardBlock } from './HintCardBlock'
import type { AttemptResult, BlockView } from './types'
import { ImageBlock } from './ImageBlock'
import { BackdropBlock, BoxBlock, ColumnsBlock, DividerBlock } from './LayoutBlocks'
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
  button: ButtonBlock,
  'drag-match': DragMatchBlock,
  box: BoxBlock,
  backdrop: BackdropBlock,
  columns: ColumnsBlock,
  divider: DividerBlock,
  'chess-diagram': ChessDiagramBlock,
  cipher: CipherBlock,
  'current-character': CurrentCharacterBlock,
  'character-picker': CharacterPickerBlock,
  inventory: InventoryBlock,
  'room-items': RoomItemsBlock,
}

interface RendererProps extends Omit<BlockProps, 'areas'> {
  /** Sends an attempt for a block inside a container, by block id. */
  attemptChild?: (blockId: string, input: unknown) => Promise<AttemptResult | null>
  /**
   * Lets the host put something around every drawn block, the ones inside containers too (the editor's preview uses
   * it to make blocks selectable). The player does not use it.
   */
  wrap?: (block: BlockView, node: ReactNode) => ReactNode
}

/** Draws a block, and the blocks inside it when it is a container. */
export function BlockRenderer({ attemptChild, wrap, ...props }: RendererProps) {
  const t = useT()
  const decorate = (node: ReactNode) => (wrap ? wrap(props.block, node) : node)
  const Block = blocks[props.block.type]
  if (!Block) return decorate(<p className="rounded-lg bg-slate-100 p-3 text-sm text-slate-600">{t('block.unsupported')}</p>)

  const areas = props.block.children
    ? Object.fromEntries(Object.entries(props.block.children).map(([area, list]) => [
        area,
        list.map((child) => (
          <BlockRenderer
            key={child.id}
            block={child}
            onAttempt={(input) => attemptChild?.(child.id, input) ?? Promise.resolve(null)}
            attemptChild={attemptChild}
            wrap={wrap}
          />
        )),
      ]))
    : undefined
  return decorate(<Block {...props} areas={areas} />)
}
