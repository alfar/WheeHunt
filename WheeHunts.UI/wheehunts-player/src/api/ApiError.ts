/**
 * A problem response from the server. `code` is the stable error code (for example "play.join.invalid") and
 * `detail` is already localised for the request language.
 */
export class ApiError extends Error {
  readonly status: number
  readonly code: string | null

  constructor(status: number, code: string | null, detail: string) {
    super(detail)
    this.name = 'ApiError'
    this.status = status
    this.code = code
  }
}
