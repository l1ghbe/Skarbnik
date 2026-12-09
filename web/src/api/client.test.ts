import { afterEach, describe, expect, it, vi } from 'vitest'
import { antiforgeryHeader, api, unauthorizedEvent } from './client'

afterEach(() => {
  vi.unstubAllGlobals()
  document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/'
})

function recordRequests() {
  const requests: Request[] = []
  vi.stubGlobal('fetch', vi.fn((input: Request | URL) => {
    if (input instanceof Request) {
      requests.push(input)
    } else {
      // The client fetching a fresh anti-forgery token: the server would set the cookie.
      document.cookie = 'XSRF-TOKEN=fresh-token; path=/'
    }
    return Promise.resolve(Response.json({}))
  }))
  return requests
}

describe('API client', () => {
  it('echoes the XSRF-TOKEN cookie in the header on writes', async () => {
    document.cookie = 'XSRF-TOKEN=abc%2B123; path=/'
    const requests = recordRequests()

    await api.POST('/api/v1/auth/logout')

    expect(requests[0]?.headers.get(antiforgeryHeader)).toBe('abc+123')
  })

  it('fetches a token first when none exists yet', async () => {
    const requests = recordRequests()

    await api.POST('/api/v1/auth/demo')

    expect(requests[0]?.headers.get(antiforgeryHeader)).toBe('fresh-token')
  })

  it('sends no anti-forgery header on reads', async () => {
    document.cookie = 'XSRF-TOKEN=abc; path=/'
    const requests = recordRequests()

    await api.GET('/api/v1/dashboard')

    expect(requests[0]?.headers.has(antiforgeryHeader)).toBe(false)
  })

  it('announces a 401 from a data endpoint so the app can show the login page', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(new Response(null, { status: 401 }))))
    const listener = vi.fn()
    globalThis.addEventListener(unauthorizedEvent, listener)

    await api.GET('/api/v1/dashboard')
    await api.GET('/api/v1/auth/me') // "not signed in" is a normal answer there

    globalThis.removeEventListener(unauthorizedEvent, listener)
    expect(listener).toHaveBeenCalledTimes(1)
  })
})
