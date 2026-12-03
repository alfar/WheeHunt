import type { ComponentType } from 'react'
import { useT } from '../i18n/I18n'
import { CodeWordBlock } from './CodeWordBlock'
import { ColourMatchBlock } from './ColourMatchBlock'
import { HintCardBlock } from './HintCardBlock'
import { ImageBlock } from './ImageBlock'
import { MorseLampBlock } from './MorseLampBlock'
import { SequenceMemoryBlock } from './SequenceMemoryBlock'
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
}

export function BlockRenderer(props: BlockProps) {
  const t = useT()
  const Block = blocks[props.block.type]
  return Block ? <Block {...props} /> : <p className="rounded-lg bg-slate-100 p-3 text-sm text-slate-600">{t('block.unsupported')}</p>
}
