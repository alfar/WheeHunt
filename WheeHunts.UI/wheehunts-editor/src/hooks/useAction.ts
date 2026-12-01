import { useCallback, useState } from 'react'
import { ApiError } from '../api/ApiError'

/** Runs a one-off server action (add, delete, start) and keeps its busy flag and last error for the page to show. */
export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)

  const run = useCallback(async <T,>(action: () => Promise<T>): Promise<T | undefined> => {
    setBusy(true)
    setError(null)
    try {
      return await action()
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, null, e instanceof Error ? e.message : String(e)))
      return undefined
    } finally {
      setBusy(false)
    }
  }, [])

  return { run, busy, error }
}
