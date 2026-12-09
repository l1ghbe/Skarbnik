import createClient from 'openapi-fetch'
import type { paths } from './schema'

/**
 * Typed API client. Requests go to the same origin: the gateway (or the Vite dev proxy) routes /api to
 * the API, so no CORS is needed (SPEC §11). `fetch` is looked up per call so tests can replace it.
 */
export const api = createClient<paths>({
  // Absolute same-origin URLs: relative ones work in a browser but not in Node-based tests.
  baseUrl: globalThis.location.origin,
  fetch: (request) => globalThis.fetch(request),
})

export class ApiError extends Error {
  readonly status: number
  readonly detail: unknown

  constructor(status: number, detail: unknown) {
    super(`API request failed with HTTP ${String(status)}`)
    this.name = 'ApiError'
    this.status = status
    this.detail = detail
  }
}

/** Returns the body of a successful response, throws {@link ApiError} otherwise (TanStack Query shows it). */
export function unwrap<T>(result: { data?: T; error?: unknown; response: Response }): T {
  if (result.data === undefined) {
    throw new ApiError(result.response.status, result.error)
  }
  return result.data
}
