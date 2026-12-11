// Danish is the default language. Every key must also exist in en.ts (the type of `en` enforces it).
// The words inside blocks live in the blocks package (wheehunts-blocks/src/i18n).
export const da = {
  'app.name': 'WheeHunts',

  'join.title': 'Join jagten',
  'join.help': 'Skriv koden, som den voksne læser op.',
  'join.code': 'Spilkode',
  'join.button': 'Start',
  'join.joining': 'Går med i jagten...',
  'join.starting': 'Starter jagten...',
  'join.pendingCard': 'Du har scannet et kort. Skriv spilkoden for at åbne det.',

  'choice.title': 'Du er allerede i gang',
  'choice.help': 'Denne telefon har et spil i gang. Vil du fortsætte det, eller starte et nyt?',
  'choice.continue': 'Fortsæt mit spil',
  'choice.startNew': 'Start et nyt spil',

  'game.noScene': 'Scan et kort for at komme i gang.',
  'game.cardCode': 'Kortets kode',
  'game.openCard': 'Åbn kort',
  'game.leave': 'Forlad spillet',
  'game.ended': 'Spillet er slut. Tak fordi I var med!',
  'game.offline': 'Ingen forbindelse. Prøver igen...',

  'journal.title': 'Fundet indtil videre',
  'journal.qr': 'QR-kode, som kan scannes med en anden telefon',
} as const
