import { useDemoStatus } from '../api/queries'
import { useLive, type LiveStatus } from './context'

const labels: Record<LiveStatus, string> = {
  connecting: 'Connecting…',
  live: 'Live',
  reconnecting: 'Reconnecting…',
  offline: 'Offline — showing the last loaded data',
}

/** Connection state in the navigation bar, so stale numbers are never mistaken for live ones. */
export function LiveIndicator() {
  const { status } = useLive()
  return (
    <span className={`live live--${status}`} role="status" aria-live="polite">
      <span className="live__dot" aria-hidden="true" /> {labels[status]}
    </span>
  )
}

/** SPEC F9: simulated events are clearly labelled. Shown only while the demo generator is on. */
export function DemoBanner() {
  const demo = useDemoStatus()
  const { lastEvent } = useLive()
  if (!demo.data?.generatorEnabled) {
    return null
  }
  return (
    <div className="demo-banner" role="note">
      <strong>Demo data.</strong> Payments and invoices are simulated every ~{demo.data.intervalSeconds} s while someone is
      watching.
      {lastEvent ? <span className="demo-banner__last"> Latest: {lastEvent.description}</span> : null}
    </div>
  )
}
