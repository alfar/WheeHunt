/**
 * A problem response from the server. `code` is the stable error code, `detail` is already localised for the
 * request language, and `parameters.path` (for invalid content) points at the offending element, for example
 * `$[1].text`.
 */
export class ApiError extends Error {
  readonly status: number
  readonly code: string | null
  readonly parameters: Record<string, unknown>
  /** Which list an error about `$[n]` belongs to, when a page saves more than one ("blocks" or "setup"). */
  source: 'blocks' | 'setup' | null = null

  constructor(status: number, code: string | null, detail: string, parameters: Record<string, unknown> = {}) {
    super(detail)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.parameters = parameters
  }

  get path(): string | null {
    const path = this.parameters.path
    return typeof path === 'string' ? path : null
  }

  /** The index of the top-level block this error is about, or about something inside it, when the path is `$[n]...`. */
  get blockIndex(): number | null {
    const match = this.path?.match(/^\$\[(\d+)\]/)
    return match ? Number(match[1]) : null
  }

  /**
   * The index, in the list at `prefix`, of the block this error is about: `$` for the top level, or for the blocks
   * inside a container `$[0].children.left`. Null when it is about a block inside that block, which belongs to the
   * list nested in it, or about something else.
   */
  blockIndexIn(prefix: string): number | null {
    const path = this.path
    if (!path?.startsWith(`${prefix}[`)) return null
    const rest = path.slice(prefix.length + 1)
    const close = rest.indexOf(']')
    const index = Number(rest.slice(0, close))
    if (close < 1 || !Number.isInteger(index)) return null
    return /^\.children\.[^.[\]]+\[/.test(rest.slice(close + 1)) ? null : index
  }
}
