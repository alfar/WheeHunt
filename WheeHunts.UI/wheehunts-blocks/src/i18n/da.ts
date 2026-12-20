// The words the blocks use themselves. Danish is the default language; every key must also exist in en.ts
// (the type of `en` enforces it). The apps keep their own strings for everything outside the blocks.
export const da = {
  'character.playing': 'Du er {name}',
  'character.change': 'Skift rolle',
  'character.pick': 'Hvem vil du være?',

  'items.carrying': 'Du bærer',
  'items.here': 'Ligger her',
  'items.nothing': 'Ingenting',
  'items.take': 'Tag',
  'items.drop': 'Læg',

  'puzzle.submit': 'Svar',
  'puzzle.answer': 'Dit svar',
  'puzzle.solved': 'Løst!',
  'puzzle.feedback.wrong': 'Det er ikke rigtigt. Prøv igen.',
  'puzzle.feedback.other': 'Prøv igen.',
  'puzzle.feedback.next-round': 'Rigtigt! Næste runde.',
  'puzzle.feedback.cut': 'Klippet!',
  'puzzle.feedback.already-cut': 'Den er allerede klippet.',
  'puzzle.round': 'Runde {round} af {rounds}',
  'puzzle.pad': 'Felt {n}',
  'puzzle.watching': 'Se godt efter ...',
  'puzzle.tapped': 'Tryk i samme rækkefølge ({count} af {total})',
  'puzzle.watch-again': 'Se igen',
  'puzzle.wire-cut': 'Ledning ({colour}), klippet',
  'puzzle.wire-cut-it': 'Klip ledningen ({colour})',
  'puzzle.your-colour': 'Din farve',
  'puzzle.target-colour': 'Farven der skal rammes',

  'colour.red': 'Rød',
  'colour.green': 'Grøn',
  'colour.blue': 'Blå',
  'colour.yellow': 'Gul',
  'colour.black': 'Sort',
  'colour.white': 'Hvid',

  'chess.label': 'Skakbræt',
  'cipher.label': 'Besked i kode',
  'block.unsupported': 'Denne opgave kan ikke vises i denne version af appen endnu.',
  'morse.lamp': 'Lampe',
} as const
