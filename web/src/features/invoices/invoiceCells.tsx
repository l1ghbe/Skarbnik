import type { CustomCellRendererProps } from 'ag-grid-react'
import { ArrowDownLeft, ArrowUpRight } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import type { InvoiceGridRow } from './invoiceGrid'

type Cell = CustomCellRendererProps<InvoiceGridRow>

/** AR money comes in, AP goes out: an arrow says which at a glance. */
export function DirectionCell({ data }: Cell) {
  if (!data || data.isTotal) {
    return null
  }
  const incoming = data.direction === 'AR'
  return (
    <span className={incoming ? 'inline-flex items-center gap-1 text-success' : 'inline-flex items-center gap-1 text-muted-foreground'}>
      {incoming ? <ArrowDownLeft className="size-3.5" aria-hidden="true" /> : <ArrowUpRight className="size-3.5" aria-hidden="true" />}
      {data.direction}
    </span>
  )
}

export function StatusCell({ data }: Cell) {
  if (!data || data.isTotal) {
    return null
  }
  if (data.status === 'Open' && (data.daysOverdue ?? 0) > 0) {
    return <Badge variant="warning">Overdue</Badge>
  }
  const variant = data.status === 'Paid' ? 'success' : data.status === 'Cancelled' ? 'outline' : 'secondary'
  return <Badge variant={variant}>{data.status}</Badge>
}

export function OverdueCell({ data }: Cell) {
  const days = data?.daysOverdue ?? 0
  return days > 0 ? <span className="font-medium text-warning">{days} d</span> : null
}
