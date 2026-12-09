import type { QueryClient } from '@tanstack/react-query'
import type { AlertMessage, Dashboard, InvoicesChangedMessage } from '../api/types'

/** A pushed event as the UI remembers it (the latest one is shown in the demo banner). */
export interface LiveEvent {
  description: string
  source: string
  receivedAt: number
}

/**
 * What each hub message does to the cached server state (SPEC §7.3). KPIs arrive complete and replace the cache.
 * Invoice rows are applied to an open grid as transactions (the invoice feed, step 2.4); here the cached invoice
 * lists are only marked stale, so a later visit reloads them instead of showing rows from before the change.
 */
export const liveHandlers = {
  KpisChanged(client: QueryClient, dashboard: Dashboard) {
    client.setQueryData(['dashboard'], dashboard)
  },
  InvoicesChanged(client: QueryClient, message: InvoicesChangedMessage): LiveEvent {
    void client.invalidateQueries({ queryKey: ['invoices'], refetchType: 'none' })
    void client.invalidateQueries({ queryKey: ['fx-exposure'] }) // cash and open items moved
    void client.invalidateQueries({ queryKey: ['limits'] }) // so do the measured limit values
    return { description: message.description, source: message.source, receivedAt: Date.now() }
  },
  AlertChanged(client: QueryClient, alert: AlertMessage): LiveEvent {
    void client.invalidateQueries({ queryKey: ['alerts'] })
    void client.invalidateQueries({ queryKey: ['limits'] })
    return {
      description: `${alert.severity} ${alert.status.toLowerCase()}: ${alert.ruleName} — ${alert.scopeLabel}`,
      source: 'limits',
      receivedAt: Date.now(),
    }
  },
}
