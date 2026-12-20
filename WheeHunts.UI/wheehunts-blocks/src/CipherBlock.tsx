import { CipherLines, type CipherLinesData } from './glyphs/CipherLines'
import { useT } from './i18n/I18n'
import { str, type BlockProps } from './types'

/**
 * A message in a code, shown as a hint. The server sends only the written signs (never the plain message), so this draws them
 * and nothing else. A message with nothing to draw (a key-only sheet) draws nothing.
 */
export function CipherBlock({ block }: BlockProps) {
  const t = useT()
  const lines = Array.isArray(block.content.lines) ? (block.content.lines as CipherLinesData) : []
  if (lines.length === 0) return null
  return (
    <div role="group" aria-label={t('cipher.label')} className="rounded-lg bg-white p-4 shadow-sm ring-1 ring-slate-200">
      <CipherLines lines={lines} cipher={str(block.content, 'cipher') ?? ''} style={str(block.content, 'style') === 'crosses' ? 'crosses' : 'grid'} />
    </div>
  )
}
