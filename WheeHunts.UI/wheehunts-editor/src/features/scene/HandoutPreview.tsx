import type { SetupBlock } from '../../api/types'
import { useT } from '../../i18n/I18n'
import { SetupBlockView } from '../print/documents'
import { HandoutSelection } from '../print/handoutSelection'
import { handoutPages } from './setupTree'

interface Props {
  /** The top-level block of the handout section being edited: a `handout`, or one block loose in the section. */
  handout: SetupBlock
  /** Every top-level block of the section, so a loose block is shown with the loose blocks that share its page. */
  blocks: SetupBlock[]
  selectedId: string | null
  onSelect: (id: string) => void
  className?: string
}

const PAGE_MM = 297

/**
 * The handout as it prints: an A4 sheet with its blocks one under the other, drawn by the same code as the print view. A faint
 * line marks about where a long handout runs onto a second page (the browser's own print preview is the exact one).
 */
export function HandoutPreview({ handout, blocks, selectedId, onSelect, className }: Props) {
  const t = useT()
  const page = handoutPages(blocks).find((p) => p.key === handout.id || p.blocks.some((b) => b.id === handout.id))
  const content = page?.blocks ?? []
  return (
    <div className={className}>
      <HandoutSelection.Provider value={{ selectedId, onSelect }}>
        <div
          data-testid="handout-page"
          className="mx-auto w-[210mm] min-h-[297mm] bg-white p-[10mm] shadow-md"
          style={{ backgroundImage: `linear-gradient(to bottom, transparent calc(${PAGE_MM}mm - 1px), #cbd5e1 calc(${PAGE_MM}mm - 1px))`, backgroundSize: `100% ${PAGE_MM}mm` }}
        >
          {content.length === 0
            ? <p className="text-sm text-slate-400">{t('handout.preview.empty')}</p>
            : <div className="flex flex-col gap-3">{content.map((b) => <SetupBlockView key={b.id} block={b} />)}</div>}
        </div>
      </HandoutSelection.Provider>
      <p className="mt-2 text-center text-xs text-slate-500">{t('handout.preview.pageBreak')}</p>
    </div>
  )
}
