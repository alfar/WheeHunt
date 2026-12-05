import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { useT } from '../i18n/I18n'

interface Props {
  /** What the help is about, so a screen reader hears "Help: Items" and not just "Help" for each of many icons. */
  topic?: string
  children: ReactNode
}

/**
 * A small "?" that shows an explanation when asked for and takes no room until then. The text opens in a box under
 * the icon, over the page, and closes with the icon, with Escape, or with a click anywhere else.
 */
export function HelpIcon({ topic, children }: Props) {
  const t = useT()
  const [open, setOpen] = useState(false)
  const wrapper = useRef<HTMLSpanElement>(null)
  const panelId = useId()

  useEffect(() => {
    if (!open) return
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false) }
    const onPointer = (e: PointerEvent) => { if (!wrapper.current?.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('keydown', onKey)
    document.addEventListener('pointerdown', onPointer)
    return () => {
      document.removeEventListener('keydown', onKey)
      document.removeEventListener('pointerdown', onPointer)
    }
  }, [open])

  return (
    <span ref={wrapper} className="relative inline-flex">
      <button
        type="button"
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        aria-label={topic ? t('common.help.about', { topic }) : t('common.help')}
        onClick={() => setOpen((o) => !o)}
        className="inline-flex h-6 w-6 items-center justify-center rounded-full border border-slate-300 bg-white text-xs font-bold text-slate-600 hover:border-teal-600 hover:text-teal-700 focus:outline-2 focus:outline-offset-2 focus:outline-teal-600 aria-expanded:border-teal-600 aria-expanded:bg-teal-50 aria-expanded:text-teal-800"
      >
        <span aria-hidden="true">?</span>
      </button>
      {open && (
        <div
          id={panelId}
          role="note"
          className="absolute left-0 top-full z-20 mt-2 w-80 max-w-[calc(100vw-2rem)] rounded-md border border-slate-200 bg-white p-3 text-sm font-normal text-slate-700 shadow-lg"
        >
          {children}
        </div>
      )}
    </span>
  )
}
