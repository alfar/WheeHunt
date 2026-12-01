import { str, type BlockProps } from './types'

const styles: Record<string, string> = {
  body: 'text-lg leading-relaxed text-slate-800',
  heading: 'text-3xl font-bold text-slate-900',
  hint: 'rounded-lg bg-amber-50 p-3 text-base italic text-amber-900 ring-1 ring-amber-200',
}

export function TextBlock({ block }: BlockProps) {
  const style = str(block.content, 'style') ?? 'body'
  const Tag = style === 'heading' ? 'h2' : 'p'
  return <Tag className={`whitespace-pre-line ${styles[style] ?? styles.body}`}>{str(block.content, 'text')}</Tag>
}
