import { useEffect, useState } from 'react'
import { useT } from '../i18n/I18n'
import { str, type BlockProps } from './types'

/**
 * A lamp that blinks the timing the server sent: alternating on/off lengths in units, starting with "on".
 * The message itself never reaches the phone. After the last blink the lamp rests for a word gap and repeats.
 */
export function MorseLampBlock({ block }: BlockProps) {
  const t = useT()
  const unitMs = typeof block.content.unitMs === 'number' ? block.content.unitMs : 300
  const units = Array.isArray(block.content.units) ? (block.content.units as number[]) : []
  const unitsKey = units.join(',')
  const [on, setOn] = useState(false)

  useEffect(() => {
    const lengths = unitsKey === '' ? [] : unitsKey.split(',').map(Number)
    if (lengths.length === 0) return

    let timer: ReturnType<typeof setTimeout>
    let index = 0
    const step = () => {
      setOn(index % 2 === 0)
      const wait = lengths[index] * unitMs
      index += 1
      if (index < lengths.length) {
        timer = setTimeout(step, wait)
      } else {
        // The last entry is an "on"; switch off, rest for a word gap, then start over.
        timer = setTimeout(() => {
          setOn(false)
          timer = setTimeout(() => { index = 0; step() }, 7 * unitMs)
        }, wait)
      }
    }
    step()
    return () => clearTimeout(timer)
  }, [unitsKey, unitMs])

  return (
    <div className="flex flex-col items-center gap-3 rounded-xl bg-slate-900 p-6">
      <div
        role="img"
        aria-label={t('morse.lamp')}
        className={`h-24 w-24 rounded-full transition-colors duration-75 ${on ? 'bg-yellow-300 shadow-[0_0_48px_16px_rgba(253,224,71,0.7)]' : 'bg-slate-700'}`}
      />
      {str(block.content, 'prompt') && <p className="text-center text-base text-slate-200">{str(block.content, 'prompt')}</p>}
    </div>
  )
}
