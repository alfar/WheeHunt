import { useT, type MessageKey } from '../../i18n/I18n'

// Printed colours, exact on paper. The name is written next to each wire as well, for a black-and-white printer.
const wireColours: Record<string, { hex: string; name: MessageKey }> = {
  red: { hex: '#dc2626', name: 'colour.red' },
  blue: { hex: '#2563eb', name: 'colour.blue' },
  yellow: { hex: '#facc15', name: 'colour.yellow' },
  green: { hex: '#16a34a', name: 'colour.green' },
  black: { hex: '#0f172a', name: 'colour.black' },
  white: { hex: '#ffffff', name: 'colour.white' },
}

/** What a `wire-manual` block says: the wires from top to bottom, and the order to cut them in (indexes into the wires). */
export function readWireManual(config: Record<string, unknown>): { wires: string[]; order: number[] } {
  const wires = Array.isArray(config.wires) ? config.wires.filter((w): w is string => typeof w === 'string') : []
  const order = Array.isArray(config.cutOrder)
    ? config.cutOrder.filter((i): i is number => Number.isInteger(i) && i >= 0 && i < wires.length)
    : []
  return { wires, order }
}

/**
 * One entry of a wire manual as it prints: the wires drawn in their colours, top to bottom as on the puzzle, each with the
 * step it is cut in, or a dash when it is left alone. The children find the entry whose colours match the real wires.
 */
export function WireManualSheet({ config, className = '' }: { config: Record<string, unknown>; className?: string }) {
  const t = useT()
  const { wires, order } = readWireManual(config)
  return (
    <ul className={`flex w-full break-inside-avoid flex-col gap-2 rounded-md border border-slate-500 p-[4mm] ${className}`}>
      {wires.map((colour, index) => {
        const style = wireColours[colour] ?? wireColours.black
        const step = order.indexOf(index) + 1
        return (
          <li key={index} className="flex items-center gap-3">
            <span className="w-14 text-xs text-slate-600">{t(style.name)}</span>
            <span
              className="h-3 flex-1 rounded-full border border-slate-700"
              style={{ backgroundColor: style.hex, printColorAdjust: 'exact', WebkitPrintColorAdjust: 'exact' }}
            />
            <span className="w-14 whitespace-nowrap text-right text-lg font-bold">{step > 0 ? `✂ ${step}` : '–'}</span>
          </li>
        )
      })}
    </ul>
  )
}
