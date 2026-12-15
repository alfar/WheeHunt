import { XMarkIcon } from '@heroicons/react/24/outline'
import { useId, type CSSProperties, type KeyboardEvent, type Ref } from 'react'
import { Button } from '../../components/ui'
import { useT } from '../../i18n/I18n'

/** The small card that offers a tour. It sits in the corner and blocks nothing. */
export function TourOffer({ text, onStart, onDecline, className = '' }: {
  text: string
  onStart: () => void
  onDecline: () => void
  className?: string
}) {
  const t = useT()
  const textId = useId()
  return (
    <section
      aria-label={t('tour.offer.region')}
      aria-describedby={textId}
      className={`flex w-80 max-w-[calc(100vw-2rem)] flex-col gap-3 rounded-lg border border-teal-200 bg-white p-4 text-sm text-slate-800 shadow-lg ${className}`}
    >
      <p id={textId} className="font-medium">{text}</p>
      <div className="flex gap-2">
        <Button variant="primary" onClick={onStart}>{t('tour.offer.start')}</Button>
        <Button onClick={onDecline}>{t('tour.offer.no')}</Button>
      </div>
      <p className="text-xs text-slate-500">{t('tour.offer.hint')}</p>
    </section>
  )
}

interface StepProps {
  title: string
  body: string
  /** Zero-based. */
  index: number
  total: number
  onBack: () => void
  onNext: () => void
  /** Ends the tour: the cross, the Skip button and Escape all do this. */
  onSkip: () => void
  style?: CSSProperties
  cardRef?: Ref<HTMLDivElement>
  className?: string
}

/** One step of a running tour: what it is about, where we are, and the way forward, back or out. */
export function TourStepCard({ title, body, index, total, onBack, onNext, onSkip, style, cardRef, className = '' }: StepProps) {
  const t = useT()
  const titleId = useId()
  const bodyId = useId()
  const last = index === total - 1

  // The tour is a small modal of its own while it runs: Tab stays inside the card.
  const trap = (e: KeyboardEvent<HTMLDivElement>) => {
    if (e.key !== 'Tab') return
    const items = Array.from(e.currentTarget.querySelectorAll<HTMLElement>('button:not([disabled])'))
    if (items.length === 0) return
    const first = items[0]
    const end = items[items.length - 1]
    if (e.shiftKey && document.activeElement === first) { e.preventDefault(); end.focus() }
    else if (!e.shiftKey && document.activeElement === end) { e.preventDefault(); first.focus() }
  }

  return (
    <div
      ref={cardRef}
      role="dialog"
      aria-label={t('tour.step.region')}
      aria-labelledby={titleId}
      aria-describedby={bodyId}
      onKeyDown={trap}
      style={style}
      className={`flex w-80 max-w-[calc(100vw-1rem)] flex-col gap-2 rounded-lg bg-white p-4 text-sm text-slate-800 shadow-xl ring-1 ring-slate-200 ${className}`}
    >
      <div className="flex items-start justify-between gap-2">
        <h2 id={titleId} className="text-base font-semibold text-slate-900">{title}</h2>
        <button
          type="button"
          onClick={onSkip}
          aria-label={t('tour.skip')}
          title={t('tour.skip')}
          className="-mr-2 -mt-1 rounded-md px-2 py-1 text-slate-500 hover:bg-slate-100 focus:outline-2 focus:outline-teal-600"
        >
          <XMarkIcon className="size-5" aria-hidden="true" />
        </button>
      </div>
      <p id={bodyId}>{body}</p>
      <div className="mt-1 flex items-center gap-2">
        <span className="mr-auto text-xs text-slate-500">{t('tour.progress', { current: index + 1, total })}</span>
        {index > 0 && <Button onClick={onBack}>{t('tour.back')}</Button>}
        <Button variant="primary" onClick={onNext} data-tour-next>{last ? t('tour.finish') : t('tour.next')}</Button>
      </div>
    </div>
  )
}
