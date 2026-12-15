import type { MessageKey } from '../../i18n/I18n'

/** The documents a parent can print, in the order they are needed. */
export const DOCUMENTS = [
  { id: 'test', title: 'print.doc.test', help: 'print.doc.test.help' },
  { id: 'start', title: 'print.doc.start', help: 'print.doc.start.help' },
  { id: 'cards', title: 'print.doc.cards', help: 'print.doc.cards.help' },
  { id: 'companions', title: 'print.doc.companions', help: 'print.doc.companions.help' },
  { id: 'setup', title: 'print.doc.setup', help: 'print.doc.setup.help' },
  { id: 'runbook', title: 'print.doc.runbook', help: 'print.doc.runbook.help' },
  { id: 'reset', title: 'print.doc.reset', help: 'print.doc.reset.help' },
] as const satisfies readonly { id: string; title: MessageKey; help: MessageKey }[]
