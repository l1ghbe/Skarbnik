import { QueryClient } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import type { AlertMessage, Dashboard, InvoicesChangedMessage } from '../api/types'
import { liveHandlers } from './events'

const dashboard = { asOf: '2026-12-09', forecast: [] } as unknown as Dashboard

describe('live handlers', () => {
  it('replaces the cached dashboard with pushed KPIs', () => {
    const client = new QueryClient()
    client.setQueryData(['dashboard'], { asOf: 'old' })

    liveHandlers.KpisChanged(client, dashboard)

    expect(client.getQueryData(['dashboard'])).toEqual(dashboard)
  })

  it('marks invoice lists stale without refetching them, refreshes exposure and remembers what happened', () => {
    const client = new QueryClient()
    const invalidate = vi.spyOn(client, 'invalidateQueries')
    const message: InvoicesChangedMessage = {
      added: [], updated: [], removed: [], source: 'demo-generator', description: 'Payment received', occurredAt: '',
    }

    const event = liveHandlers.InvoicesChanged(client, message)

    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['invoices'], refetchType: 'none' })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['fx-exposure'] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['limits'] })
    expect(event).toMatchObject({ description: 'Payment received', source: 'demo-generator' })
  })

  it('describes an alert change in words', () => {
    const client = new QueryClient()
    const alert = { severity: 'Breach', status: 'Open', ruleName: 'Single customer share', scopeLabel: 'Nordhafen' } as AlertMessage

    expect(liveHandlers.AlertChanged(client, alert).description).toBe('Breach open: Single customer share — Nordhafen')
  })
})
