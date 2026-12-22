import { useEffect, useState } from 'react'
import { useT } from './i18n/I18n'
import { PuzzleCard } from './PuzzleCard'
import { str, type AttemptResult, type BlockProps } from './types'

const padColours = ['bg-red-500', 'bg-blue-500', 'bg-yellow-400', 'bg-green-500', 'bg-purple-500', 'bg-orange-500', 'bg-pink-500', 'bg-teal-500', 'bg-slate-500']

/**
 * Simon. The server sends only the part of the sequence for the current round (`show`). The pads flash it once
 * when it changes (and again on request); the player taps it back and the whole round goes to the server at once.
 */
export function SequenceMemoryBlock({ block, onAttempt }: BlockProps) {
  const t = useT()
  const pads = typeof block.content.pads === 'number' ? block.content.pads : 4
  const speedMs = typeof block.content.speedMs === 'number' ? block.content.speedMs : 600
  const round = typeof block.content.round === 'number' ? block.content.round : 1
  const rounds = typeof block.content.rounds === 'number' ? block.content.rounds : 1
  const showKey = Array.isArray(block.content.show) ? (block.content.show as number[]).join(',') : ''

  const [taps, setTaps] = useState<number[]>([])
  const [lit, setLit] = useState<number | null>(null)
  const [watching, setWatching] = useState(false)
  const [replay, setReplay] = useState(0)
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<AttemptResult | null>(null)

  const solved = block.solved || result?.status === 'solved'

  // Flash the sequence whenever it changes, and again when the player asks.
  useEffect(() => {
    if (solved || showKey === '') return
    const sequence = showKey.split(',').map(Number)
    // Taps are cleared where an attempt ends and where a replay is asked for, so nothing to reset here.
    const timers: ReturnType<typeof setTimeout>[] = [setTimeout(() => setWatching(true), 0)]
    sequence.forEach((pad, i) => {
      timers.push(setTimeout(() => setLit(pad), 400 + i * speedMs))
      timers.push(setTimeout(() => setLit(null), 400 + i * speedMs + speedMs * 0.6))
    })
    timers.push(setTimeout(() => setWatching(false), 400 + sequence.length * speedMs))
    return () => { timers.forEach(clearTimeout); setLit(null); setWatching(false) }
  }, [showKey, speedMs, replay, solved])

  const tap = async (pad: number) => {
    if (watching || busy) return
    const next = [...taps, pad]
    setTaps(next)
    setLit(pad)
    setTimeout(() => setLit(null), 150)
    if (next.length < round) return
    setBusy(true)
    const outcome = await onAttempt(next)
    setBusy(false)
    setResult(outcome)
    setTaps([])
  }

  return (
    <PuzzleCard prompt={str(block.content, 'prompt')} solved={solved} showSolved={block.content.showSolved === true} result={result}>
      <p className="mb-2 text-sm text-slate-600">{t('puzzle.round', { round, rounds })}</p>
      <div className="grid grid-cols-3 gap-3">
        {Array.from({ length: pads }, (_, pad) => (
          <button
            key={pad}
            type="button"
            aria-label={t('puzzle.pad', { n: pad + 1 })}
            disabled={watching || busy}
            onClick={() => void tap(pad)}
            className={`aspect-square rounded-xl ${padColours[pad % padColours.length]} ${lit === pad ? 'opacity-100 ring-4 ring-slate-900' : 'opacity-60'} disabled:cursor-default`}
          />
        ))}
      </div>
      <div className="mt-3 flex items-center justify-between">
        <span className="text-sm text-slate-600">{watching ? t('puzzle.watching') : t('puzzle.tapped', { count: taps.length, total: round })}</span>
        <button type="button" disabled={watching || busy} onClick={() => { setTaps([]); setReplay((n) => n + 1) }} className="rounded-lg px-3 py-2 text-base font-semibold text-teal-800 disabled:text-slate-400">
          {t('puzzle.watch-again')}
        </button>
      </div>
    </PuzzleCard>
  )
}
