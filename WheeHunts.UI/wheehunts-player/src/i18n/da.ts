// Danish is the default language. Every key must also exist in en.ts (the type of `en` enforces it).
// The words inside blocks live in the blocks package (wheehunts-blocks/src/i18n).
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

  'journal.title': 'Fundet indtil videre',
  'journal.qr': 'QR-kode, som kan scannes med en anden telefon',
} as const
