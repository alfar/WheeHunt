import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { AcademicCapIcon } from '@heroicons/react/24/outline'
import { useT } from '../../i18n/I18n'
import { placeCard, type Box, type Size } from './placement'
import { TourOffer, TourStepCard } from './TourCards'
import { clearRequest, markSeen, mountTour, offeredTour, requestTour, setRunning, unmountTour, useTourState, type Seen, type TourId } from './tourStore'
import { tours, type TourStep } from './tours'

/** Room around the highlighted element, so the ring does not touch it. */
const ringPad = 4
/** Until the card has been measured. */
const guess: Size = { width: 320, height: 180 }

interface Scope {
  /** Where to look for the `data-tour` anchors: the open dialog this tour lives in, or the whole page. */
  root: ParentNode
  /** Where the tour draws. Inside a modal dialog it must be the dialog itself: everything outside it cannot be reached. */
  host: HTMLElement
}

const isShown = (el: HTMLElement) => el.getClientRects().length > 0

/**
 * A guided tour, offered the first time its screen is shown and again whenever the Tour button asks for it. Put one
 * `<Tour id=... />` in the screen it belongs to. Inside a modal `<Dialog>` it finds the dialog by itself and draws there, so
 * the tour works the same on a page and in a dialog. While it runs, the rest of the screen is dimmed and cannot be clicked.
 */
export function Tour({ id }: { id: TourId }) {
  const t = useT()
  const state = useTourState()
  const marker = useRef<HTMLSpanElement>(null)
  const [scope, setScope] = useState<Scope | null>(null)
  const [run, setRun] = useState<{ steps: readonly TourStep[]; index: number } | null>(null)
  const [rect, setRect] = useState<Box | null>(null)
  const [size, setSize] = useState<Size>(guess)
  const card = useRef<HTMLDivElement>(null)
  const returnFocus = useRef<HTMLElement | null>(null)
  const running = run !== null
  // The card only exists once the highlighted element has been measured.
  const measured = rect !== null

  // Known to the store while it is on screen, so that one offer shows at a time.
  useEffect(() => {
    mountTour(id)
    return () => unmountTour(id)
  }, [id])

  useEffect(() => {
    const dialog = marker.current?.closest('dialog')
    setScope(dialog ? { root: dialog, host: dialog } : { root: document, host: document.body })
  }, [])

  const find = useCallback(
    (step: TourStep) => {
      const el = scope?.root.querySelector<HTMLElement>(`[data-tour="${step.anchor}"]`)
      return el && isShown(el) ? el : null
    },
    [scope],
  )

  const end = useCallback((how: Seen) => {
    markSeen(id, how)
    setRun(null)
    setRect(null)
    setRunning(null)
    returnFocus.current?.focus()
    returnFocus.current = null
  }, [id])

  const start = useCallback(() => {
    // Only the steps whose element is on screen now: a blueprint has no Play button, a hunt with no scenes no map to point at.
    const steps = tours[id].steps.filter((step) => find(step))
    if (steps.length === 0) return
    returnFocus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
    setRunning(id)
    setRun({ steps, index: 0 })
  }, [find, id])

  // A replay from the Tour button.
  useEffect(() => {
    if (state.request !== id || !scope) return
    clearRequest()
    if (state.running === null) start()
  }, [state.request, state.running, id, scope, start])

  // Whatever way this screen goes away (the dialog closes, the page changes), the tour goes with it.
  const runningRef = useRef(false)
  useEffect(() => { runningRef.current = running }, [running])
  useEffect(() => () => { if (runningRef.current) setRunning(null) }, [])

  const step = run ? run.steps[run.index] : null

  // Show the current step: bring its element into view and follow it while the page moves or resizes.
  useEffect(() => {
    if (!run || !step) return
    const el = find(step)
    if (!el) {
      // It went away since the tour began (a list was emptied): move on, or finish when nothing is left.
      if (run.index < run.steps.length - 1) setRun({ ...run, index: run.index + 1 })
      else end('done')
      return
    }
    el.scrollIntoView({ block: 'nearest', inline: 'nearest' })
    const measure = () => {
      const r = el.getBoundingClientRect()
      setRect({ top: r.top, left: r.left, width: r.width, height: r.height })
    }
    measure()
    const observer = new ResizeObserver(measure)
    observer.observe(el)
    window.addEventListener('resize', measure)
    window.addEventListener('scroll', measure, true)
    return () => {
      observer.disconnect()
      window.removeEventListener('resize', measure)
      window.removeEventListener('scroll', measure, true)
    }
  }, [run, step, find, end])

  // The card's real size, for placing it, and the keyboard: focus the way forward, and Escape ends the tour.
  useLayoutEffect(() => {
    const el = card.current
    if (!el) return
    const { width, height } = el.getBoundingClientRect()
    setSize((s) => (s.width === width && s.height === height ? s : { width, height }))
  }, [step, measured])
  useEffect(() => {
    if (!running) return
    card.current?.querySelector<HTMLElement>('[data-tour-next]')?.focus()
  }, [running, step, measured])
  useEffect(() => {
    if (!running) return
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return
      // Not for the dialog or the page under the tour: only the tour ends.
      e.preventDefault()
      e.stopPropagation()
      end('dismissed')
    }
    document.addEventListener('keydown', onKey, true)
    return () => document.removeEventListener('keydown', onKey, true)
  }, [running, end])

  const go = (by: number) => {
    if (!run) return
    const index = run.index + by
    if (index >= run.steps.length) end('done')
    else if (index >= 0) setRun({ ...run, index })
  }

  const offering = !running && scope !== null && offeredTour(state) === id

  return (
    <>
      <span ref={marker} hidden />
      {scope && offering && createPortal(
        <TourOffer
          text={t(tours[id].offer)}
          onStart={start}
          onDecline={() => markSeen(id, 'dismissed')}
          className="fixed bottom-4 right-4 z-60"
        />,
        scope.host,
      )}
      {scope && run && step && rect && createPortal(
        <>
          {/* Nothing behind the tour can be clicked while it runs. */}
          <div className="fixed inset-0 z-70" aria-hidden="true" />
          <div
            aria-hidden="true"
            className="pointer-events-none fixed z-71 rounded-md ring-2 ring-teal-400 shadow-[0_0_0_9999px_rgba(15,23,42,0.4)]"
            style={{ top: rect.top - ringPad, left: rect.left - ringPad, width: rect.width + 2 * ringPad, height: rect.height + 2 * ringPad }}
          />
          <TourStepCard
            cardRef={card}
            className="fixed z-72"
            style={placeCard(
              { top: rect.top - ringPad, left: rect.left - ringPad, width: rect.width + 2 * ringPad, height: rect.height + 2 * ringPad },
              size,
              { width: window.innerWidth, height: window.innerHeight },
              step.prefer,
            )}
            title={t(step.title)}
            body={t(step.body)}
            index={run.index}
            total={run.steps.length}
            onBack={() => go(-1)}
            onNext={() => go(1)}
            onSkip={() => end('dismissed')}
          />
        </>,
        scope.host,
      )}
    </>
  )
}

/** Starts the tour of the screen it is on again, shown as a circled question mark. Put it next to the `<Tour>` it replays. */
export function TourButton({ id, className = '' }: { id: TourId; className?: string }) {
  const t = useT()
  return (
    <button
      type="button"
      aria-label={t('tour.button.title')}
      title={t('tour.button.title')}
      onClick={() => requestTour(id)}
      className={`inline-flex shrink-0 items-center justify-center rounded-full p-1 text-slate-500 transition-colors hover:bg-slate-100 hover:text-teal-700 focus:outline-2 focus:outline-offset-2 focus:outline-teal-600 ${className}`}
    >
      <AcademicCapIcon className="size-6" aria-hidden="true" />
    </button>
  )
}
