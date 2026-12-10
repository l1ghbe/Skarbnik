import { Sparkles } from 'lucide-react'
import { useDemoStatus } from '@/api/queries'
import { cn } from '@/lib/utils'
import { useLive, type LiveStatus } from './context'

const labels: Record<LiveStatus, string> = {
  connecting: 'Connecting…',
  live: 'Live',
  reconnecting: 'Reconnecting…',
  offline: 'Offline — showing the last loaded data',
}

const tones: Record<LiveStatus, string> = {
  connecting: 'bg-warning',
  live: 'bg-success',
  reconnecting: 'bg-warning',
  offline: 'bg-destructive',
}

/** Connection state in the top bar, so stale numbers are never mistaken for live ones. */
export function LiveIndicator() {
  const { status } = useLive()
  return (
    <span
      className={cn(
        'inline-flex h-7 items-center gap-2 rounded-full border bg-card px-2.5 text-xs font-medium',
        status === 'offline' ? 'text-destructive' : 'text-muted-foreground',
      )}
      role="status"
      aria-live="polite"
    >
      <span className="relative flex size-2" aria-hidden="true">
        {status === 'live' ? <span className="absolute inline-flex size-full animate-ping rounded-full bg-success opacity-60" /> : null}
        <span className={cn('relative inline-flex size-2 rounded-full', tones[status])} />
      </span>
      {labels[status]}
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
    <div className="relative flex items-center gap-2 border-b bg-primary/[0.06] px-4 py-2 text-[13px] lg:px-6" role="note">
      <Sparkles className="size-3.5 shrink-0 text-primary" aria-hidden="true" />
      <span className="min-w-0 truncate">
        <strong className="font-semibold">Demo data.</strong> Payments and invoices are simulated every ~{demo.data.intervalSeconds} s while
        someone is watching.
        {lastEvent ? (
          <span key={lastEvent.description} className="text-muted-foreground animate-in fade-in-0 slide-in-from-left-1 duration-500">
            {' '}
            Latest: {lastEvent.description}
          </span>
        ) : null}
      </span>
    </div>
  )
}
