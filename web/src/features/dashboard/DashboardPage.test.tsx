import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DashboardPage } from './DashboardPage'

const pln = (amount: string) => ({ amount, currency: 'PLN' })

const dashboard = {
  asOf: '2026-12-09',
  cashToday: pln('10443.82'),
  minimumForecastCash: pln('-10234.27'),
  runwayMonths: null,
  overdueReceivables: pln('700.00'),
  forecast: [],
}
const exposure = {
  asOf: '2026-12-09',
  rows: [
    { currency: 'EUR', netPln: pln('665.73'), tableNo: '238/A/NBP/2026', tableDate: '2026-12-08' },
    { currency: 'USD', netPln: pln('0.00'), tableNo: '238/A/NBP/2026', tableDate: '2026-12-08' },
  ],
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('DashboardPage', () => {
  it('shows the API numbers formatted, never recalculated', async () => {
    vi.stubGlobal('fetch', vi.fn((request: Request) =>
      Promise.resolve(Response.json(request.url.endsWith('/fx/exposure') ? exposure : dashboard)),
    ))

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <DashboardPage />
      </QueryClientProvider>,
    )

    expect(await screen.findByText(`10 443,82 PLN`)).toBeDefined()
    expect(screen.getByText(`-10 234,27 PLN`)).toBeDefined()
    expect(screen.getByText(`700,00 PLN`)).toBeDefined()
    expect(screen.getByText('∞')).toBeDefined() // runway null = net inflow
    expect(await screen.findByText(`EUR: 665,73 PLN`)).toBeDefined()
    expect(screen.getByText('NBP table 238/A/NBP/2026 of 08.12.2026')).toBeDefined()
    expect(screen.getByText('Business date 09.12.2026 (Europe/Warsaw)')).toBeDefined()
  })

  it('explains a failed load', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(new Response(null, { status: 503 }))))

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <DashboardPage />
      </QueryClientProvider>,
    )

    expect((await screen.findByRole('alert')).textContent).toContain('HTTP 503')
  })
})
