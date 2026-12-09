import { createContext, useContext } from 'react'
import type { InvoicesChangedMessage } from '../api/types'
import type { Subscribe } from '../grid/stream'
import type { LiveEvent } from './events'

export type LiveStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

export interface LiveState {
  status: LiveStatus
  lastEvent: LiveEvent | null
}

export const LiveContext = createContext<LiveState>({ status: 'offline', lastEvent: null })

export function useLive(): LiveState {
  return useContext(LiveContext)
}

/** A tiny in-tab publish/subscribe channel; screens subscribe to pushes they turn into their own updates. */
export interface Feed<T> {
  subscribe: Subscribe<T>
  publish(value: T): void
}

export function createFeed<T>(): Feed<T> {
  const listeners = new Set<(value: T) => void>()
  return {
    subscribe(listener) {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    publish(value) {
      for (const listener of listeners) {
        listener(value)
      }
    },
  }
}

export const InvoiceFeedContext = createContext<Feed<InvoicesChangedMessage>>(createFeed())

/** Pushed invoice changes, for the grid to apply as transactions (step 2.4). */
export function useInvoiceFeed(): Feed<InvoicesChangedMessage> {
  return useContext(InvoiceFeedContext)
}
