import { createContext, useContext } from 'react'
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
