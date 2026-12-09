import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Alert, LimitRule } from '../../api/types'
import { LimitsPage } from './LimitsPage'

const viewer = { id: '1', email: 'demo@skarbnik.local', displayName: 'Demo visitor', role: 'Viewer', canWrite: false, isDemo: true }
const analyst = { ...viewer, role: 'Analyst', canWrite: true, isDemo: false }

const rule: LimitRule = {
  id: 'r1', type: 'CustomerConcentration', name: 'Single customer share', unit: 'BasisPoints', direction: 'AboveIsWorse',
  warningThreshold: 2500, breachThreshold: 3500, enabled: true, status: 'Breach', scopeCount: 12,
  worst: [{ scopeKey: 'c1', scopeLabel: 'Nordhafen', value: 4012, status: 'Breach' }],
}

const alert: Alert = {
  id: 'a1', ruleId: 'r1', ruleType: 'CustomerConcentration', ruleName: 'Single customer share', unit: 'BasisPoints',
  scopeKey: 'c1', scopeLabel: 'Nordhafen', severity: 'Breach', status: 'Open', observedValue: 4012,
  warningThreshold: 2500, breachThreshold: 3500, openedAt: '2026-12-09T08:00:00Z', updatedAt: '2026-12-09T08:00:00Z',
  acknowledgedAt: null, acknowledgementComment: null, resolvedAt: null,
}

function serve(me: typeof viewer) {
  const posted: { url: string; body: unknown }[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: Request | URL) => {
    const request = input instanceof Request ? input : new Request(input)
    const url = new URL(request.url)
    if (request.method === 'POST') {
      posted.push({ url: url.pathname, body: await request.json() })
      return Response.json({ ...alert, status: 'Acknowledged' })
    }
    if (url.pathname === '/api/v1/auth/me') return Response.json(me)
    if (url.pathname === '/api/v1/auth/antiforgery') return new Response(null, { status: 204 })
    if (url.pathname === '/api/v1/limits') return Response.json({ rules: [rule] })
    if (url.pathname === '/api/v1/alerts') {
      const resolved = url.searchParams.get('status') === 'Resolved'
      return Response.json({ items: resolved ? [] : [alert], page: 1, pageSize: 200, totalCount: resolved ? 0 : 1 })
    }
    return new Response(null, { status: 404 })
  }))
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <LimitsPage />
    </QueryClientProvider>,
  )
  return posted
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('LimitsPage', () => {
  // Testing Library collapses the non-breaking spaces of the page into plain ones before matching.
  it('shows rules and alerts in their units: basis points as percent', async () => {
    serve(viewer)

    expect(await screen.findByText('above 25,00 %')).toBeDefined()
    expect(screen.getByText('above 35,00 %')).toBeDefined()
    expect(screen.getByText('12 customers measured')).toBeDefined()
    expect(await screen.findByText(/Now 40,12 %/)).toBeDefined()
  })

  it('keeps acknowledging disabled for the demo viewer, with the reason', async () => {
    serve(viewer)

    const button = await screen.findByRole('button', { name: 'Acknowledge' })
    await waitFor(() => { expect((button as HTMLButtonElement).disabled).toBe(true) })
    expect(button.getAttribute('title')).toBe('Demo accounts are read-only.')
  })

  it('lets an analyst acknowledge with a comment', async () => {
    const posted = serve(analyst)

    const open = await screen.findByRole('button', { name: 'Acknowledge' })
    await waitFor(() => { expect((open as HTMLButtonElement).disabled).toBe(false) })
    fireEvent.click(open)
    const submit = screen.getByRole('button', { name: 'Acknowledge' })
    expect((submit as HTMLButtonElement).disabled).toBe(true) // no comment yet
    fireEvent.change(screen.getByLabelText('Comment (required)'), { target: { value: '  Calling the customer ' } })
    fireEvent.click(submit)

    await waitFor(() => { expect(posted).toHaveLength(1) })
    expect(posted[0]).toEqual({ url: '/api/v1/alerts/a1/acknowledge', body: { comment: 'Calling the customer' } })
  })
})
