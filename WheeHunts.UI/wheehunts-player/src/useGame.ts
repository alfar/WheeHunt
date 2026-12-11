import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { ApiError } from './api/ApiError'
import { createHttpPlayApi } from './api/httpPlayApi'
import type { ActionResponse, AttemptResult, JoinResponse, PlayerView } from './api/types'
import { detectLocale } from './i18n/I18n'
import {
  clearPendingCard, clearPendingJoin, clearPendingStart, readDeviceToken, saveDeviceToken, takeJoinCodeFromUrl, takePendingCardFromUrl,
  takeStartTokenFromUrl,
} from './storage'

const POLL_MS = 3000

/** A code that came in with the link: the hunt's start code or a running game's join code. */
interface Entry {
  kind: 'start' | 'join'
  value: string
  error: string | null
  busy: boolean
}

/**
 * The one place the player talks to the server: joins with the code, polls the view (cheaply, with the ETag),
 * and sends the player's actions. Every action answers with the fresh view, so the screen never has to guess.
 */
export function useGame() {
  // Scanning the start QR ("new game") or the join QR ("join that game") means "as a new phone", so it replaces whatever
  // this phone remembered. The start code wins if a link somehow carries both.
  const [boot] = useState(() => {
    const startToken = takeStartTokenFromUrl()
    const joinCode = startToken ? null : takeJoinCodeFromUrl()
    const remembered = readDeviceToken()
    // A phone that already has a game and scans the start code is asked what it wants: carry on, or start a new game.
    const choosing = startToken !== null && remembered !== null
    const entry: Entry | null = choosing
      ? null
      : startToken
        ? { kind: 'start', value: startToken, error: null, busy: true }
        : joinCode ? { kind: 'join', value: joinCode, error: null, busy: true } : null
    if (entry) saveDeviceToken(null)
    return { entry, choosing, token: entry ? null : remembered }
  })
  const token = useRef<string | null>(boot.token)
  const [hasToken, setHasToken] = useState(boot.token !== null)
  const [autoJoin, setAutoJoin] = useState<Entry | null>(boot.entry)
  // A phone that has a game and scans a start code: first the server says whether the code is for the same hunt ('checking'),
  // and only then is it asked whether to continue or start anew ('asking'). The start code stays in session storage meanwhile.
  const [choosing, setChoosing] = useState<'checking' | 'asking' | null>(boot.choosing ? 'checking' : null)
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

  /** Enters a game with the code (join) or the hunt's start code. Resolves with a message to show, or null when it worked. */
  const enter = useCallback(async (call: () => Promise<JoinResponse>): Promise<string | null> => {
    try {
      const response = await call()
      token.current = response.deviceToken
      saveDeviceToken(response.deviceToken)
      etag.current = null
      apply(response.view)
      setHasToken(true)
      return null
    } catch (e) {
      return e instanceof ApiError ? e.message : '...'
    }
  }, [apply])

  const join = useCallback((code: string) => enter(() => api.join(code)), [api, enter])

  // Entered by scanning a QR: use the code from the link once. A wrong or replaced code, an ended game, an unfinished hunt or
  // a full hunt falls back to the join screen with the reason shown (and, for a join code, the code filled in).
  useEffect(() => {
    if (!autoJoin?.busy || autoJoinStarted.current) return
    autoJoinStarted.current = true
    if (autoJoin.kind === 'start') clearPendingStart()
    else clearPendingJoin()
    const call = autoJoin.kind === 'start' ? () => api.start(autoJoin.value) : () => api.join(autoJoin.value)
    void enter(call).then((error) => {
      setAutoJoin(error === null ? null : { ...autoJoin, error, busy: false })
    })
  }, [autoJoin, api, enter])

  const continueGame = useCallback(() => {
    clearPendingStart()
    setChoosing(null)
  }, [])

  /** Forgets this phone's game and starts a new one from the start code. */
  const beginStart = useCallback((startToken: string) => {
    forget()
    setChoosing(null)
    setAutoJoin({ kind: 'start', value: startToken, error: null, busy: true })
  }, [forget])

  const startNewGame = useCallback(() => {
    const startToken = takeStartTokenFromUrl()
    if (startToken) beginStart(startToken)
    else continueGame()
  }, [beginStart, continueGame])

  useEffect(() => {
    if (choosing !== 'checking') return
    const startToken = takeStartTokenFromUrl()
    if (!startToken) { setChoosing(null); return }
    let live = true
    api.startMatches(startToken).then(
      (same) => { if (live) { if (same) setChoosing('asking'); else beginStart(startToken) } },
      // The server forgot this phone (401): nothing to continue. Any other failure: ask, since carrying on is the safe choice.
      (e) => { if (live) { if (e instanceof ApiError) beginStart(startToken); else setChoosing('asking') } },
    )
    return () => { live = false }
  }, [choosing, api, beginStart])

  return {
    view,
    /** True while the server is asked whether a scanned start code is for the game this phone is in. */
    checkingStart: choosing === 'checking',
    /** True while a phone is asked whether to continue its game (same hunt) or start a new one. */
    choosingStart: choosing === 'asking',
    continueGame,
    startNewGame,
    /** True while the code from a scanned QR is being used. */
    autoJoining: autoJoin?.busy ?? false,
    /** True when it is the start code (a new game) and not a join code. */
    autoStarting: autoJoin?.kind === 'start',
    /** After a failed automatic entry: why it did not work, and the join code from the link (a start code is a secret, never shown). */
    failedJoin: autoJoin && !autoJoin.busy ? { code: autoJoin.kind === 'join' ? autoJoin.value : '', error: autoJoin.error } : null,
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
