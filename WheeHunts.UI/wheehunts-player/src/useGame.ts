import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { ApiError } from './api/ApiError'
import { createHttpPlayApi } from './api/httpPlayApi'
import type { ActionResponse, AttemptResult, PlayerView } from './api/types'
import { detectLocale } from './i18n/I18n'
import { clearPendingCard, clearPendingJoin, readDeviceToken, saveDeviceToken, takeJoinCodeFromUrl, takePendingCardFromUrl } from './storage'

const POLL_MS = 3000

/**
 * The one place the player talks to the server: joins with the code, polls the view (cheaply, with the ETag),
 * and sends the player's actions. Every action answers with the fresh view, so the screen never has to guess.
 */
export function useGame() {
  // Scanning the join QR means "join this game as a new phone", so it replaces whatever this phone remembered.
  const [boot] = useState(() => {
    const joinCode = takeJoinCodeFromUrl()
    if (joinCode) saveDeviceToken(null)
    return { joinCode, token: joinCode ? null : readDeviceToken() }
  })
  const token = useRef<string | null>(boot.token)
  const [hasToken, setHasToken] = useState(boot.token !== null)
  const [autoJoin, setAutoJoin] = useState<{ code: string; error: string | null; busy: boolean } | null>(
    boot.joinCode ? { code: boot.joinCode, error: null, busy: true } : null,
  )
  const autoJoinStarted = useRef(false)
  const [view, setView] = useState<PlayerView | null>(null)
  const [offline, setOffline] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)
  const [pendingCard, setPendingCard] = useState<string | null>(takePendingCardFromUrl)

  const etag = useRef<string | null>(null)
  const current = useRef<PlayerView | null>(null)

  const apply = useCallback((next: PlayerView) => {
    current.current = next
    setView(next)
  }, [])

  const forget = useCallback(() => {
    token.current = null
    saveDeviceToken(null)
    etag.current = null
    current.current = null
    setView(null)
    setHasToken(false)
  }, [])

  const api = useMemo(
    () => createHttpPlayApi({ getLanguage: detectLocale, getDeviceToken: () => token.current, onUnauthorized: forget }),
    [forget],
  )

  // Poll while we hold a device token. A poll that answers 401 means the server forgot this phone (forget() runs).
  useEffect(() => {
    if (!hasToken) return
    let stopped = false
    let timer: ReturnType<typeof setTimeout>

    const tick = async () => {
      if (stopped) return
      if (!document.hidden) {
        try {
          const result = await api.poll(etag.current)
          if (stopped) return
          setOffline(false)
          // Ignore a poll that was answered before our own latest action.
          if (result.changed && result.view.version >= (current.current?.version ?? 0)) {
            etag.current = result.etag
            apply(result.view)
          }
        } catch (e) {
          if (!stopped && !(e instanceof ApiError)) setOffline(true)
        }
      }
      timer = setTimeout(tick, POLL_MS)
    }

    const onVisible = () => {
      if (!document.hidden) {
        clearTimeout(timer)
        void tick()
      }
    }

    void tick()
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      stopped = true
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [hasToken, api, apply])

  /** Runs one action and shows its result. Returns the attempt outcome (for puzzles), or null. */
  const run = useCallback(async (action: () => Promise<ActionResponse>): Promise<AttemptResult | null> => {
    setNotice(null)
    try {
      const response = await action()
      etag.current = null // the answer is newer than anything we polled
      apply(response.view)
      setOffline(false)
      return response.attempt
    } catch (e) {
      if (e instanceof ApiError) {
        if (e.status !== 401) setNotice(e.message)
      } else {
        setOffline(true)
      }
      return null
    }
  }, [apply])

  const openCard = useCallback((cardToken: string) => run(() => api.openScene(cardToken)).then(() => undefined), [api, run])

  // A card scanned before joining opens as soon as the phone is in the game.
  useEffect(() => {
    if (view && pendingCard) {
      setPendingCard(null)
      clearPendingCard()
      void openCard(pendingCard)
    }
  }, [view, pendingCard, openCard])

  /** Joins with the code. Resolves with a message to show, or null when it worked. */
  const join = useCallback(async (code: string): Promise<string | null> => {
    try {
      const response = await api.join(code)
      token.current = response.deviceToken
      saveDeviceToken(response.deviceToken)
      etag.current = null
      apply(response.view)
      setHasToken(true)
      return null
    } catch (e) {
      return e instanceof ApiError ? e.message : '...'
    }
  }, [api, apply])

  // Joined by scanning the join QR: try the code from the link once. A wrong code or an ended game falls back
  // to the join screen with the code filled in and the reason shown.
  useEffect(() => {
    if (!autoJoin?.busy || autoJoinStarted.current) return
    autoJoinStarted.current = true
    clearPendingJoin()
    void join(autoJoin.code).then((error) => {
      setAutoJoin(error === null ? null : { code: autoJoin.code, error, busy: false })
    })
  }, [autoJoin, join])

  return {
    view,
    /** True while the code from a scanned join QR is being used. */
    autoJoining: autoJoin?.busy ?? false,
    /** After a failed automatic join: the code from the link and why it did not work. */
    failedJoin: autoJoin && !autoJoin.busy ? { code: autoJoin.code, error: autoJoin.error } : null,
    /** True while we have a device token but the first view has not arrived yet. */
    restoring: hasToken && view === null,
    hasPendingCard: pendingCard !== null,
    offline,
    notice,
    join,
    leave: forget,
    actions: {
      onAttempt: (blockId: string, input: unknown) => run(() => api.attempt(blockId, input)),
      onOpenCard: (cardToken: string) => void openCard(cardToken),
      onTake: (item: string) => void run(() => api.take(item)),
      onDrop: (item: string) => void run(() => api.drop(item)),
      onChooseCharacter: (id: string) => void run(() => api.chooseCharacter(id)),
    },
  }
}
