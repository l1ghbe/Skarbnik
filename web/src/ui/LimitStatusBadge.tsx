import { CircleCheck, OctagonAlert, TriangleAlert } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import type { LimitStatus } from '../api/types'

const look = {
  Ok: { variant: 'success', icon: CircleCheck, text: 'OK' },
  Warning: { variant: 'warning', icon: TriangleAlert, text: 'Warning' },
  Breach: { variant: 'destructive', icon: OctagonAlert, text: 'Breach' },
} as const

/** A limit's state, in the same colours everywhere: green within bounds, amber warning, red breach. */
export function LimitStatusBadge({ status }: { status: LimitStatus }) {
  const { variant, icon: Icon, text } = look[status]
  return (
    <Badge variant={variant}>
      <Icon aria-hidden="true" />
      {text}
    </Badge>
  )
}
