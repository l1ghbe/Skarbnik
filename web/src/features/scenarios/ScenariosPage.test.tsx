import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FxShockResult, LimitRule, ScenarioView } from '../../api/types'
import { ScenariosPage } from './ScenariosPage'
import { sliderValue, toShocks } from './shocks'

const pln = (amount: string) => ({ amount, currency: 'PLN' as const })

const rule = (status: LimitRule['status'], value: number): LimitRule => ({
  id: 'cash', type: 'MinForecastCash', name: 'Minimum forecast cash', unit: 'PlnMinor', direction: 'BelowIsWorse',
  warningThreshold: 150_000_000, breachThreshold: 100_000_000, enabled: true, status, scopeCount: 1,
  worst: [{ scopeKey: 'company', scopeLabel: 'Company', value, status }],
})

const view = (cash: string, minimum: string, netPln: string, midRate: string, limit: LimitRule): ScenarioView => ({
  dashboard: {
    asOf: '2026-12-09', cashToday: pln(cash), minimumForecastCash: pln(minimum), runwayMonths: null,
    overdueReceivables: pln('700.00'), forecast: [],
  },
  exposure: [{
    currency: 'EUR', openReceivables: { amount: '100.00', currency: 'EUR' }, openPayables: { amount: '0.00', currency: 'EUR' },
    cash: { amount: '0.00', currency: 'EUR' }, net: { amount: '100.00', currency: 'EUR' }, midRate, tableNo: 't',
    tableDate: '2026-12-09', netPln: pln(netPln),
  }],
  limits: [limit],
})

const result: FxShockResult = {
  shocks: { EUR: -0.05 },
  baseline: view('1200000.00', '1260000.00', '443.82', '4.4382', rule('Warning', 126_000_000)),
  scenario: view('1150000.00', '980000.00', '421.63', '4.21629', rule('Breach', 98_000_000)),
}

// jsdom has no ResizeObserver; the Radix slider measures its thumb with one.
beforeEach(() => {
  vi.stubGlobal('ResizeObserver', class {
    observe() { /* nothing to measure in jsdom */ }
    unobserve() { /* idem */ }
    disconnect() { /* idem */ }
  })
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('toShocks', () => {
  it('turns typed percentages into relative shocks, skipping empty and zero', () => {
    expect(toShocks({ EUR: '-5', USD: '' })).toEqual({ EUR: -0.05 })
    expect(toShocks({ EUR: '−2,5', USD: '3' })).toEqual({ EUR: -0.025, USD: 0.03 })
    expect(toShocks({ EUR: '0', USD: 'abc' })).toEqual({})
    expect(toShocks({ EUR: '1.234', USD: '' })).toEqual({ EUR: 0.0123 }) // whole hundredths of a percent
  })
})

describe('sliderValue', () => {
  it('places the thumb at the typed value, clamped to the slider range', () => {
    expect(sliderValue('-5')).toBe(-5)
    expect(sliderValue('−2,5')).toBe(-2.5)
    expect(sliderValue('35')).toBe(20)
    expect(sliderValue('')).toBe(0)
    expect(sliderValue('abc')).toBe(0)
  })
})

describe('ScenariosPage', () => {
  it('runs EUR −5% and shows the change next to the baseline, including a limit that moves', async () => {
    const posted: unknown[] = []
    vi.stubGlobal('fetch', vi.fn(async (input: Request) => {
      if (input.method === 'POST' && new URL(input.url).pathname === '/api/v1/scenarios/fx-shock') {
        posted.push(await input.json())
        return Response.json(result)
      }
      return new Response(null, { status: 204 })
    }))
    render(
      <QueryClientProvider client={new QueryClient()}>
        <ScenariosPage />
      </QueryClientProvider>,
    )

    fireEvent.click(screen.getByRole('button', { name: 'EUR −5%' }))
    fireEvent.click(screen.getByRole('button', { name: 'Run' }))

    await waitFor(() => { expect(posted).toEqual([{ shocks: { EUR: -0.05 } }]) })
    // Testing Library collapses the non-breaking spaces of the page into plain ones before matching.
    expect(await screen.findByText('-50 000,00')).toBeDefined() // cash today change, exact
    expect(screen.getByText('-280 000,00')).toBeDefined() // forecast minimum change
    expect(screen.getByText('-22,19')).toBeDefined() // EUR exposure in PLN
    expect(screen.getByText('status changes')).toBeDefined()
    expect(screen.getByText('Breach')).toBeDefined()
  })
})
