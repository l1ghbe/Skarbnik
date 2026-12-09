import createClient, { type Middleware } from 'openapi-fetch'
import type { paths } from './schema'

export const antiforgeryHeader = 'X-XSRF-TOKEN'
const antiforgeryCookie = 'XSRF-TOKEN'
const safeMethods = new Set(['GET', 'HEAD', 'OPTIONS'])

/** Fired when any API call answers 401, so the app can send the user to the login page. */
export const unauthorizedEvent = 'skarbnik:unauthorized'

export function readCookie(name: string): string | undefined {
  const prefix = `${name}=`
  const entry = document.cookie.split('; ').find((c) => c.startsWith(prefix))
  return entry === undefined ? undefined : decodeURIComponent(entry.slice(prefix.length))
}

/**
 * SPEC §11 / AGENTS §6: the session is an HttpOnly cookie the browser sends by itself; for writes we also
 * echo the readable XSRF-TOKEN cookie in a header, which a cross-site page cannot do.
 */
const antiforgery: Middleware = {
  async onRequest({ request }) {
    if (safeMethods.has(request.method)) {
      return request
    }
    if (readCookie(antiforgeryCookie) === undefined) {
      await globalThis.fetch(new URL('/api/v1/auth/antiforgery', globalThis.location.origin))
    }
    const token = readCookie(antiforgeryCookie)
    if (token !== undefined) {
      request.headers.set(antiforgeryHeader, token)
    }
    return request
  },
  onResponse({ request, response }) {
    if (response.status === 401 && !new URL(request.url).pathname.startsWith('/api/v1/auth/')) {
      globalThis.dispatchEvent(new Event(unauthorizedEvent))
    }
    return response
  },
}

/**
 * Typed API client. Requests go to the same origin: the gateway (or the Vite dev proxy) routes /api to
 * the API, so no CORS is needed (SPEC §11). `fetch` is looked up per call so tests can replace it.
 */
export const api = createClient<paths>({
  // Absolute same-origin URLs: relative ones work in a browser but not in Node-based tests.
  baseUrl: globalThis.location.origin,
  fetch: (request) => globalThis.fetch(request),
})
api.use(antiforgery)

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
