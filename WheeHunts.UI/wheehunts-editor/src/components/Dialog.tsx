import { XMarkIcon } from '@heroicons/react/24/outline'
import { useEffect, useId, useRef, type ReactNode } from 'react'
import { useT } from '../i18n/I18n'

interface Props {
  open: boolean
  /** Asked for by Escape, by a click outside the box and by the close button. The page decides whether to close. */
  onClose: () => void
  title: string
  children: ReactNode
  /** `md` suits a short form; `xl` suits lists and two columns. */
  size?: 'md' | 'xl'
  /**
   * The content fills the space under the title and scrolls itself (for a fixed footer): give it `min-h-0 flex-1 flex-col`
   * with a scrolling middle. Without it the content scrolls as a whole, with padding.
   */
  ownLayout?: boolean
}

const widths = { md: 'w-[min(32rem,calc(100vw-2rem))]', xl: 'w-[min(62rem,calc(100vw-2rem))]' }

/**
 * A modal dialog on the browser's own `<dialog>`: while it is open the rest of the page cannot be reached, focus
 * moves into it and goes back to where it was when it closes, and Escape asks to close it. Its content is only
 * rendered while it is open, so a form inside starts empty every time.
 */
export function Dialog({ open, onClose, title, children, size = 'md', ownLayout = false }: Props) {
  const t = useT()
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const dialog = ref.current
    if (!dialog) return
    if (open && !dialog.open) dialog.showModal()
    if (!open && dialog.open) dialog.close()
  }, [open])

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      // Escape: let the page decide, instead of the browser closing the box by itself. The browser's own request
      // to close ("cancel") only comes from real key presses, so the key is also handled here.
      onCancel={(e) => { e.preventDefault(); onClose() }}
      onKeyDown={(e) => { if (e.key === 'Escape') { e.preventDefault(); onClose() } }}
      // The box has no padding of its own, so a click on the dialog itself is a click on the dim area around the content.
      onClick={(e) => { if (e.target === ref.current) onClose() }}
      className={`m-auto ${widths[size]} overflow-hidden rounded-lg bg-white p-0 text-slate-900 shadow-xl backdrop:bg-slate-900/50`}
    >
      {open && (
        <div className="flex max-h-[min(85vh,calc(100dvh-4rem))] flex-col">
          <div className="flex shrink-0 items-start justify-between gap-4 px-6 pt-6 pb-4">
            <h2 id={titleId} className="text-lg font-semibold text-slate-900">{title}</h2>
            <button
              type="button"
              onClick={onClose}
              aria-label={t('common.close')}
              className="-mr-2 -mt-1 rounded-md px-2 py-1 text-slate-500 hover:bg-slate-100 focus:outline-2 focus:outline-teal-600"
            >
              <XMarkIcon className="size-5" aria-hidden="true" />
            </button>
          </div>
          {/* The title stays put; only the content scrolls. A dialog with its own footer lays itself out (`ownLayout`). */}
          <div className={ownLayout ? 'flex min-h-0 flex-1 flex-col' : 'flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-6 pt-1 pb-6'}>
            {children}
          </div>
        </div>
      )}
    </dialog>
  )
}
