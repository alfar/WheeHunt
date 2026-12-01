import { useCallback, useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/ApiError'

export type SaveStatus = 'saved' | 'dirty' | 'saving' | 'error'

export interface Autosave<T> {
  value: T
  /** Replace the draft (or derive the next one from the current). Schedules an automatic save. */
  update: (next: T | ((current: T) => T)) => void
  status: SaveStatus
  error: ApiError | null
  /** Save right now (the Save button). */
  saveNow: () => Promise<void>
}

/**
 * A local draft that saves itself shortly after the last edit, and can be saved on demand. Last write wins:
 * there is no conflict handling. A failed save keeps the draft, shows the error, and is retried by the next
 * edit or by the Save button, never in a loop.
 */
export function useAutosave<T>(initial: T, save: (value: T) => Promise<void>, delayMs = 1500): Autosave<T> {
  const [value, setValue] = useState(initial)
  const [status, setStatus] = useState<SaveStatus>('saved')
  const [error, setError] = useState<ApiError | null>(null)

  const latest = useRef(initial)
  const dirty = useRef(false)
  const inFlight = useRef(false)
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined)
  const saveRef = useRef(save)
  useEffect(() => { saveRef.current = save })

  const flush: () => Promise<void> = useCallback(async () => {
    clearTimeout(timer.current)
    if (!dirty.current) return
    if (inFlight.current) {
      timer.current = setTimeout(flush, 300)
      return
    }

    inFlight.current = true
    dirty.current = false
    setStatus('saving')
    try {
      await saveRef.current(latest.current)
      setError(null)
      setStatus(dirty.current ? 'dirty' : 'saved')
    } catch (e) {
      dirty.current = true
      setError(e instanceof ApiError ? e : new ApiError(0, null, e instanceof Error ? e.message : String(e)))
      setStatus('error')
    } finally {
      inFlight.current = false
    }
  }, [])

  const update = useCallback((next: T | ((current: T) => T)) => {
    const resolved = typeof next === 'function' ? (next as (current: T) => T)(latest.current) : next
    latest.current = resolved
    dirty.current = true
    setValue(resolved)
    setStatus('dirty')
    clearTimeout(timer.current)
    timer.current = setTimeout(flush, delayMs)
  }, [flush, delayMs])

  // Leaving the page with unsaved edits: try to save, and make the browser ask before closing the tab.
  useEffect(() => {
    const warn = (e: BeforeUnloadEvent) => {
      if (dirty.current) e.preventDefault()
    }
    window.addEventListener('beforeunload', warn)
    return () => {
      window.removeEventListener('beforeunload', warn)
      void flush()
    }
  }, [flush])

  return { value, update, status, error, saveNow: flush }
}
