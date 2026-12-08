import type { da } from './da'

export const en: Record<keyof typeof da, string> = {
  'app.name': 'WheeHunts',

  'join.title': 'Join the hunt',
  'join.help': 'Type the code the grown-up reads out.',
  'join.code': 'Game code',
  'join.button': 'Start',
  'join.joining': 'Joining the hunt...',
  'join.pendingCard': 'You scanned a card. Type the game code to open it.',

  'game.noScene': 'Scan a card to get started.',
  'game.cardCode': 'Code on the card',
  'game.openCard': 'Open card',
  'game.leave': 'Leave the game',
  'game.ended': 'The game is over. Thanks for playing!',
  'game.offline': 'No connection. Trying again...',

  'character.pick': 'Who do you want to be?',
  'character.playing': 'You are {name}',
  'character.change': 'Change role',

  'items.carrying': 'You are carrying',
  'items.here': 'Lying here',
  'items.nothing': 'Nothing',
  'items.take': 'Take',
  'items.drop': 'Drop',

  'journal.title': 'Found so far',
  'journal.qr': 'QR code to scan with another phone',

  'puzzle.submit': 'Answer',
  'puzzle.answer': 'Your answer',
  'puzzle.solved': 'Solved!',
  'puzzle.feedback.wrong': 'That is not right. Try again.',
  'puzzle.feedback.other': 'Try again.',
  'puzzle.feedback.next-round': 'Correct! Next round.',
  'puzzle.feedback.cut': 'Snip!',
  'puzzle.feedback.already-cut': 'That one is already cut.',
  'puzzle.round': 'Round {round} of {rounds}',
  'puzzle.pad': 'Pad {n}',
  'puzzle.watching': 'Watch closely ...',
  'puzzle.tapped': 'Tap them in the same order ({count} of {total})',
  'puzzle.watch-again': 'Watch again',
  'puzzle.wire-cut': 'Wire ({colour}), cut',
  'puzzle.wire-cut-it': 'Cut the wire ({colour})',
  'puzzle.your-colour': 'Your colour',
  'puzzle.target-colour': 'The colour to match',

  'colour.red': 'Red',
  'colour.green': 'Green',
  'colour.blue': 'Blue',
  'colour.yellow': 'Yellow',
  'colour.black': 'Black',
  'colour.white': 'White',

  'block.unsupported': 'This puzzle cannot be shown in this version of the app yet.',
  'morse.lamp': 'Lamp',
}
