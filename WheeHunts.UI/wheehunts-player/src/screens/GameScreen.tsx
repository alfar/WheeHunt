import { useState } from 'react'
import type { AttemptResult, ItemStack, JournalEntry, PlayerView } from '../api/types'
import { BlockRenderer } from '../blocks/BlockRenderer'
import { useT } from '../i18n/I18n'

export interface GameActions {
  onAttempt: (blockId: string, input: unknown) => Promise<AttemptResult | null>
  onOpenCard: (token: string) => void
  onTake: (item: string) => void
  onDrop: (item: string) => void
  onChooseCharacter: (characterId: string) => void
  onLeave: () => void
}

interface Props extends GameActions {
  view: PlayerView
  /** The last poll failed: show that we are retrying. */
  offline?: boolean
  /** A message from the last action (already in the player's language), or null. */
  notice?: string | null
}

/** Everything one phone sees. Pure: it renders a `PlayerView` and reports taps; it never talks to the server. */
export function GameScreen({ view, offline, notice, ...actions }: Props) {
  const t = useT()
  const [changing, setChanging] = useState(false)
  const needsCharacter = (view.characters.length > 0 && view.character === null) || changing

  return (
    <div className="mx-auto flex min-h-screen max-w-md flex-col gap-5 p-4 pb-16">
      <header className="flex items-center justify-between gap-3">
        <h1 className="text-xl font-bold text-teal-800">{view.title}</h1>
        {view.character && view.characters.length > 1 && (
          <button type="button" className="text-sm text-teal-700 underline" onClick={() => setChanging(true)}>
            {t('character.change')}
          </button>
        )}
      </header>

      {view.status === 'Ended' && <p role="status" className="rounded-lg bg-teal-50 p-3 text-center text-lg text-teal-900">{t('game.ended')}</p>}
      {offline && <p role="status" className="rounded-lg bg-amber-50 p-3 text-center text-sm text-amber-900">{t('game.offline')}</p>}
      {notice && <p role="alert" className="rounded-lg bg-red-50 p-3 text-base text-red-800">{notice}</p>}

      {needsCharacter ? (
        <CharacterPicker view={view} onChoose={(id) => { setChanging(false); actions.onChooseCharacter(id) }} />
      ) : (
        <>
          {view.character && <p className="text-sm text-slate-500">{t('character.playing', { name: view.character.name })}</p>}

          {view.scene ? (
            <section className="flex flex-col gap-4">
              {view.scene.blocks.map((block) => (
                <BlockRenderer
                  key={block.id}
                  block={block}
                  onAttempt={(input) => actions.onAttempt(block.id, input)}
                  attemptChild={actions.onAttempt}
                />
              ))}
            </section>
          ) : (
            <NoScene onOpenCard={actions.onOpenCard} />
          )}

          <Items title={t('items.carrying')} items={view.inventory} action={t('items.drop')} onAction={actions.onDrop} />
          {view.scene && <Items title={t('items.here')} items={view.sceneItems} action={t('items.take')} onAction={actions.onTake} />}
          <Journal entries={view.journal} />
        </>
      )}

      <button type="button" className="mt-4 self-center text-sm text-slate-500 underline" onClick={actions.onLeave}>
        {t('game.leave')}
      </button>
    </div>
  )
}

function CharacterPicker({ view, onChoose }: { view: PlayerView; onChoose: (id: string) => void }) {
  const t = useT()
  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-2xl font-bold text-slate-900">{t('character.pick')}</h2>
      {view.characters.map((c) => (
        <button
          key={c.id}
          type="button"
          onClick={() => onChoose(c.id)}
          className="rounded-xl bg-white p-4 text-left text-lg font-semibold shadow-sm ring-1 ring-slate-200 active:bg-slate-50"
        >
          {c.name}
        </button>
      ))}
    </section>
  )
}

/** Shown before any card is scanned. Normally the phone camera opens a card link; typing the code is the fallback. */
function NoScene({ onOpenCard }: { onOpenCard: (token: string) => void }) {
  const t = useT()
  const [token, setToken] = useState('')
  return (
    <section className="flex flex-col gap-3 rounded-xl bg-white p-4 shadow-sm ring-1 ring-slate-200">
      <p className="text-lg text-slate-700">{t('game.noScene')}</p>
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (token.trim()) onOpenCard(token.trim()) }}>
        <input
          aria-label={t('game.cardCode')}
          placeholder={t('game.cardCode')}
          value={token}
          onChange={(e) => setToken(e.target.value)}
          autoCapitalize="none"
          autoComplete="off"
          spellCheck={false}
          className="min-w-0 flex-1 rounded-lg border border-slate-300 px-3 py-2 font-mono text-base"
        />
        <button type="submit" disabled={token.trim() === ''} className="rounded-lg bg-teal-700 px-4 py-2 font-semibold text-white disabled:bg-teal-300">
          {t('game.openCard')}
        </button>
      </form>
    </section>
  )
}

function Items({ title, items, action, onAction }: { title: string; items: ItemStack[]; action: string; onAction: (item: string) => void }) {
  const t = useT()
  return (
    <section>
      <h2 className="mb-2 text-sm font-semibold uppercase tracking-wide text-slate-500">{title}</h2>
      {items.length === 0 ? (
        <p className="text-sm text-slate-400">{t('items.nothing')}</p>
      ) : (
        <ul className="flex flex-col gap-2">
          {items.map((stack) => (
            <li key={stack.item} className="flex items-center justify-between rounded-lg bg-white px-3 py-2 ring-1 ring-slate-200">
              <span className="text-base">{stack.item}{stack.count > 1 && <span className="text-slate-500"> × {stack.count}</span>}</span>
              <button type="button" className="rounded-md px-3 py-1 text-sm font-medium text-teal-700 ring-1 ring-teal-300 active:bg-teal-50" onClick={() => onAction(stack.item)}>
                {action}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

function Journal({ entries }: { entries: JournalEntry[] }) {
  const t = useT()
  if (entries.length === 0) return null
  return (
    <section>
      <h2 className="mb-2 text-sm font-semibold uppercase tracking-wide text-slate-500">{t('journal.title')}</h2>
      <ul className="flex flex-col gap-2">
        {entries.map((entry) => (
          <li key={entry.seq} className="rounded-lg bg-white p-3 text-base ring-1 ring-slate-200">
            {entry.kind === 'image' && entry.content
              ? <img src={entry.content} alt="" className="w-full rounded" />
              : <span className="whitespace-pre-line">{entry.content}</span>}
          </li>
        ))}
      </ul>
    </section>
  )
}
