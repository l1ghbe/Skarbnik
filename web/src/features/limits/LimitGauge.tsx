import { cn } from '@/lib/utils'
import type { LimitStatus } from '../../api/types'

const fill: Record<LimitStatus, string> = { Ok: 'bg-success', Warning: 'bg-warning', Breach: 'bg-destructive' }

/**
 * The worst value against the two thresholds, as a bar with tick marks. Integers from the API (basis points, grosze)
 * are only used for the bar's geometry; the numbers shown next to it are formatted from the same integers.
 */
export function LimitGauge({ value, warning, breach, status, label }: {
  value: number
  warning: number
  breach: number
  status: LimitStatus
  label: string
}) {
  const max = Math.max(value, warning, breach) * 1.15 || 1
  const at = (v: number) => `${Math.min(100, Math.max(0, (v / max) * 100)).toFixed(2)}%`
  return (
    <div
      role="meter"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={Math.round(max)}
      aria-valuenow={value}
      className="relative h-2 rounded-full bg-muted"
    >
      <div className={cn('absolute inset-y-0 left-0 rounded-full transition-[width] duration-700', fill[status])} style={{ width: at(value) }} />
      <span aria-hidden="true" className="absolute -top-1 h-4 w-0.5 rounded-full bg-warning" style={{ left: at(warning) }} />
      <span aria-hidden="true" className="absolute -top-1 h-4 w-0.5 rounded-full bg-destructive" style={{ left: at(breach) }} />
    </div>
  )
}
