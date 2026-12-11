import type { da } from './da'

export const en: Record<keyof typeof da, string> = {
  'app.name': 'WheeHunts',

  'join.title': 'Join the hunt',
  'join.help': 'Type the code the grown-up reads out.',
  'join.code': 'Game code',
  'join.button': 'Start',
  'join.joining': 'Joining the hunt...',
  'join.starting': 'Starting the hunt...',
  'join.pendingCard': 'You scanned a card. Type the game code to open it.',

  'choice.title': 'You are already playing',
  'choice.help': 'This phone has a game going. Do you want to carry on with it, or start a new one?',
  'choice.continue': 'Continue my game',
  'choice.startNew': 'Start a new game',

  'game.noScene': 'Scan a card to get started.',
  'game.cardCode': 'Code on the card',
  'game.openCard': 'Open card',
  'game.leave': 'Leave the game',
  'game.ended': 'The game is over. Thanks for playing!',
  'game.offline': 'No connection. Trying again...',

  'journal.title': 'Found so far',
  'journal.qr': 'QR code to scan with another phone',
}
