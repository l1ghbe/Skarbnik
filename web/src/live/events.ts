import type { QueryClient } from '@tanstack/react-query'
import type { AlertMessage, Dashboard, InvoicesChangedMessage } from '../api/types'

/** A pushed event as the UI remembers it (the latest one is shown in the demo banner). */
export interface LiveEvent {
  description: string
  source: string
  receivedAt: number
}

/**
 * What each hub message does to the cached server state (SPEC §7.3). KPIs arrive complete and replace the cache;
 * invoice deltas refetch the grid for now — step 2.4 applies them as AG Grid transactions instead.
 */
export const liveHandlers = {
  KpisChanged(client: QueryClient, dashboard: Dashboard) {
    client.setQueryData(['dashboard'], dashboard)
  },
  InvoicesChanged(client: QueryClient, message: InvoicesChangedMessage): LiveEvent {
    void client.invalidateQueries({ queryKey: ['invoices'] })
    void client.invalidateQueries({ queryKey: ['fx-exposure'] }) // cash and open items moved
    return { description: message.description, source: message.source, receivedAt: Date.now() }
  },
  AlertChanged(client: QueryClient, alert: AlertMessage): LiveEvent {
    void client.invalidateQueries({ queryKey: ['alerts'] })
    return {
      description: `${alert.severity} ${alert.status.toLowerCase()}: ${alert.ruleName} — ${alert.scopeLabel}`,
      source: 'limits',
      receivedAt: Date.now(),
    }
  },
}
