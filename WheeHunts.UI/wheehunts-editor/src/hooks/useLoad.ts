import { useCallback, useEffect, useState } from 'react'
import { ApiError } from '../api/ApiError'

export type Loaded<T> =
  | { state: 'loading' }
  | { state: 'error'; error: ApiError }
  | { state: 'ready'; data: T }

/** Loads data when `key` changes. `reload` fetches again without flashing the loading state. */
export function useLoad<T>(load: () => Promise<T>, key: unknown): Loaded<T> & { reload: () => void } {
  const [result, setResult] = useState<Loaded<T>>({ state: 'loading' })
  const [tick, setTick] = useState(0)

  useEffect(() => {
    let cancelled = false
    load().then(
      (data) => { if (!cancelled) setResult({ state: 'ready', data }) },
      (e) => { if (!cancelled) setResult({ state: 'error', error: e instanceof ApiError ? e : new ApiError(0, null, String(e)) }) },
    )
    return () => { cancelled = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, tick])

  const reload = useCallback(() => setTick((n) => n + 1), [])
  return { ...result, reload }
}
