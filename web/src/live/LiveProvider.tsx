import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState, type ReactNode } from 'react'
import type { AlertMessage, Dashboard, InvoicesChangedMessage } from '../api/types'
import { createFeed, InvoiceFeedContext, LiveContext, type LiveState, type LiveStatus } from './context'
import { liveHandlers, type LiveEvent } from './events'

/**
 * One SignalR connection per signed-in tab (SPEC §7.3). The session cookie authenticates it; it reconnects by
 * itself and, after a gap, refetches everything because pushes sent meanwhile were missed.
 */
export function LiveProvider({ children }: { children: ReactNode }) {
  const client = useQueryClient()
  const [state, setState] = useState<LiveState>({ status: 'connecting', lastEvent: null })
  const [invoiceFeed] = useState(() => createFeed<InvoicesChangedMessage>())

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/risk')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    const setStatus = (status: LiveStatus) => {
      setState((s) => ({ ...s, status }))
    }
    const remember = (lastEvent: LiveEvent) => {
      setState((s) => ({ ...s, lastEvent }))
    }

    connection.on('KpisChanged', (d: Dashboard) => {
      liveHandlers.KpisChanged(client, d)
    })
    connection.on('InvoicesChanged', (m: InvoicesChangedMessage) => {
      remember(liveHandlers.InvoicesChanged(client, m))
      invoiceFeed.publish(m)
    })
    connection.on('AlertChanged', (a: AlertMessage) => {
      remember(liveHandlers.AlertChanged(client, a))
    })
    connection.onreconnecting(() => {
      setStatus('reconnecting')
    })
    connection.onreconnected(() => {
      setStatus('live')
      void client.invalidateQueries()
    })
    connection.onclose(() => {
      setStatus('offline')
    })

    let disposed = false
    connection.start().then(
      () => {
        if (!disposed) {
          setStatus('live')
        }
      },
      () => {
        if (!disposed) {
          setStatus('offline')
        }
      },
    )
    return () => {
      disposed = true
      if (connection.state !== HubConnectionState.Disconnected) {
        void connection.stop()
      }
    }
  }, [client, invoiceFeed])

  return (
    <LiveContext value={state}>
      <InvoiceFeedContext value={invoiceFeed}>{children}</InvoiceFeedContext>
    </LiveContext>
  )
}
