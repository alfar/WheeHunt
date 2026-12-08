// Danish is the default language. Every key must also exist in en.ts (the type of `en` enforces it).
export const da = {
  'app.name': 'WheeHunts',

  'join.title': 'Join jagten',
  'join.help': 'Skriv koden, som den voksne læser op.',
  'join.code': 'Spilkode',
  'join.button': 'Start',
  'join.joining': 'Går med i jagten...',
  'join.pendingCard': 'Du har scannet et kort. Skriv spilkoden for at åbne det.',

  'game.noScene': 'Scan et kort for at komme i gang.',
  'game.cardCode': 'Kortets kode',
  'game.openCard': 'Åbn kort',
  'game.leave': 'Forlad spillet',
  'game.ended': 'Spillet er slut. Tak fordi I var med!',
  'game.offline': 'Ingen forbindelse. Prøver igen...',

  'character.pick': 'Hvem vil du være?',
  'character.playing': 'Du er {name}',
  'character.change': 'Skift rolle',

  'items.carrying': 'Du bærer',
  'items.here': 'Ligger her',
  'items.nothing': 'Ingenting',
  'items.take': 'Tag',
  'items.drop': 'Læg',

  'journal.title': 'Fundet indtil videre',
  'journal.qr': 'QR-kode, som kan scannes med en anden telefon',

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

  'block.unsupported': 'Denne opgave kan ikke vises i denne version af appen endnu.',
  'morse.lamp': 'Lampe',
} as const
