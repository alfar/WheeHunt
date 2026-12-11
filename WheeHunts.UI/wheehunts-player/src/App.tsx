import { GameScreen } from './screens/GameScreen'
import { JoinScreen } from './screens/JoinScreen'
import { StartChoiceScreen } from './screens/StartChoiceScreen'
import { I18nProvider, useT } from './i18n/I18n'
import { useGame } from './useGame'

export default function App() {
  return (
    <I18nProvider>
      <Player />
    </I18nProvider>
  )
}

function Player() {
  const t = useT()
  const game = useGame()

  if (game.choosingStart) return <StartChoiceScreen onContinue={game.continueGame} onStartNew={game.startNewGame} />
  if (game.checkingStart) return <p role="status" className="p-8 text-center text-lg text-slate-600">{t('join.starting')}</p>
  if (game.restoring) return <p className="p-8 text-center text-slate-500">{t('app.name')}...</p>
  if (game.autoJoining) return <p role="status" className="p-8 text-center text-lg text-slate-600">{t(game.autoStarting ? 'join.starting' : 'join.joining')}</p>
  if (!game.view) {
    return (
      <JoinScreen
        onJoin={game.join}
        hasPendingCard={game.hasPendingCard}
        initialCode={game.failedJoin?.code}
        initialError={game.failedJoin?.error}
      />
    )
  }

  return <GameScreen view={game.view} offline={game.offline} notice={game.notice} onLeave={game.leave} {...game.actions} />
}
