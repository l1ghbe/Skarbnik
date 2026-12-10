import type { ColDef, RowClassRules } from 'ag-grid-community'
import { useQueryClient } from '@tanstack/react-query'
import { ArrowDownLeft, ArrowUpRight, FileText, Search, TriangleAlert, type LucideIcon } from 'lucide-react'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Segmented, type SegmentOption } from '@/components/ui/segmented'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useInvoices, useInvoiceTotals, type InvoiceFilters } from '../../api/queries'
import { DataGrid } from '../../grid/DataGrid'
import type { RowChange, Subscribe } from '../../grid/stream'
import { useInvoiceFeed } from '../../live/context'
import { formatMoney } from '../../ui/format'
import { PageHeader } from '../../ui/PageHeader'
import { LoadError, Loading } from '../../ui/Status'
import { DirectionCell, OverdueCell, StatusCell } from './invoiceCells'
import { routeDelta, toGridRow, totalsRows, type InvoiceGridRow } from './invoiceGrid'

const columns: ColDef<InvoiceGridRow>[] = [
  {
    field: 'counterparty',
    headerName: 'Counterparty',
    flex: 2.2,
    minWidth: 160,
    cellClass: 'font-medium',
    // A totals row's label runs across the text columns instead of being cut off in the first one.
    colSpan: ({ data }) => (data?.isTotal ? 4 : 1),
  },
  { field: 'number', headerName: 'Invoice no.', flex: 1.1, minWidth: 120, cellClass: 'font-mono text-[12px] text-muted-foreground' },
  { field: 'direction', headerName: 'Dir.', flex: 0.5, minWidth: 64, cellRenderer: DirectionCell },
  { field: 'amount', headerName: 'Amount', type: 'money', flex: 1, minWidth: 115 },
  { field: 'amountPln', headerName: 'Amount (PLN)', type: 'money', flex: 1.1, minWidth: 125 },
  { field: 'issueDate', headerName: 'Issued', type: 'date', flex: 0.8, minWidth: 96 },
  { field: 'dueDate', headerName: 'Due', type: 'date', flex: 0.8, minWidth: 96, sort: 'asc' },
  { field: 'daysOverdue', headerName: 'Overdue', type: 'integer', flex: 0.7, minWidth: 80, cellRenderer: OverdueCell },
  { field: 'status', headerName: 'Status', flex: 0.8, minWidth: 100, cellRenderer: StatusCell },
]

const rowClassRules: RowClassRules<InvoiceGridRow> = {
  'row-overdue': ({ data }) => (data?.daysOverdue ?? 0) > 0,
  'row-total': ({ data }) => data?.isTotal === true,
}

const directions: SegmentOption<InvoiceFilters['direction']>[] = [['All', undefined], ['Receivables', 'AR'], ['Payables', 'AP']]
const statuses: SegmentOption<InvoiceFilters['status']>[] = [['All', undefined], ['Open', 'Open'], ['Paid', 'Paid'], ['Cancelled', 'Cancelled']]
const currencies: SegmentOption<InvoiceFilters['currency']>[] = [['All', undefined], ['PLN', 'PLN'], ['EUR', 'EUR'], ['USD', 'USD']]

function Stat({ label, value, icon: Icon, tone }: { label: string; value: string | undefined; icon: LucideIcon; tone?: string }) {
  return (
    <Card aria-label={label} className="flex items-center gap-3 px-4 py-3">
      <span className={cn('grid size-9 shrink-0 place-items-center rounded-lg bg-muted', tone)}>
        <Icon className="size-4" aria-hidden="true" />
      </span>
      <div className="min-w-0">
        <p className="text-xs text-muted-foreground">{label}</p>
        {value === undefined ? <Skeleton className="mt-1 h-5 w-28" /> : <p className="truncate text-[15px] font-semibold tabular-nums">{value}</p>}
      </div>
    </Card>
  )
}

/**
 * Receivables & payables (SPEC F2). Toolbar filters run on the server, so the totals always match them. Live
 * changes are routed through the same filters on the client and applied as grid transactions (step 2.4); the
 * totals are re-asked from the server after each change rather than recomputed here.
 */
export function InvoicesPage() {
  const [filters, setFilters] = useState<InvoiceFilters>({ status: 'Open' })
  const [search, setSearch] = useState('')
  const invoices = useInvoices(filters)
  const liveTotals = useInvoiceTotals(filters)
  const feed = useInvoiceFeed()
  const client = useQueryClient()

  const rows = useMemo(() => invoices.data?.rows.map(toGridRow) ?? [], [invoices.data])
  // Whichever answer is newer: the totals that came with the rows, or the ones asked for after a live change.
  const latestTotals =
    liveTotals.data && liveTotals.dataUpdatedAt > invoices.dataUpdatedAt ? liveTotals.data : invoices.data?.totals
  const totals = useMemo(() => (latestTotals ? totalsRows(latestTotals) : []), [latestTotals])

  const refetchTotals = liveTotals.refetch
  useEffect(() => feed.subscribe(() => void refetchTotals()), [feed, refetchTotals])

  const changes = useCallback<Subscribe<RowChange<InvoiceGridRow>[]>>(
    (listener) => feed.subscribe((message) => {
      listener(routeDelta(message, filters))
    }),
    [feed, filters],
  )
  const reload = useCallback(() => void client.invalidateQueries({ queryKey: ['invoices', filters] }), [client, filters])

  return (
    <div className="flex flex-1 animate-in flex-col gap-5 duration-500 fade-in slide-in-from-bottom-1">
      <PageHeader
        title="Receivables & payables"
        description="Every open and settled invoice, updated live. Filters run on the server, so the totals always match what you see."
      />

      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Stat label="Invoices in view" value={latestTotals ? String(latestTotals.count) : undefined} icon={FileText} tone="text-primary" />
        <Stat label="Receivables" value={latestTotals ? formatMoney(latestTotals.receivables) : undefined} icon={ArrowDownLeft} tone="text-success" />
        <Stat label="Payables" value={latestTotals ? formatMoney(latestTotals.payables) : undefined} icon={ArrowUpRight} tone="text-muted-foreground" />
        <Stat
          label={latestTotals ? `Overdue · ${String(latestTotals.overdueCount)} invoices` : 'Overdue'}
          value={latestTotals ? formatMoney(latestTotals.overdueReceivables) : undefined}
          icon={TriangleAlert}
          tone="text-warning"
        />
      </div>

      <div className="flex flex-wrap items-end gap-x-5 gap-y-3">
        <Segmented label="Direction" options={directions} value={filters.direction} onChange={(direction) => { setFilters({ ...filters, direction }) }} />
        <Segmented label="Status" options={statuses} value={filters.status} onChange={(status) => { setFilters({ ...filters, status }) }} />
        <Segmented label="Currency" options={currencies} value={filters.currency} onChange={(currency) => { setFilters({ ...filters, currency }) }} />
        <label className="relative ml-auto w-full sm:w-72">
          <span className="sr-only">Search</span>
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <Input type="search" value={search} onChange={(e) => { setSearch(e.target.value) }} placeholder="Counterparty, number…" className="pl-9" />
        </label>
      </div>
      {search ? <p className="-mt-2 text-xs text-muted-foreground">Totals cover the toolbar filters, not the search text.</p> : null}
      {invoices.isPending ? <Loading what="invoices" /> : null}
      {invoices.isError ? <LoadError what="invoices" error={invoices.error} /> : null}
      {invoices.data ? (
        <DataGrid<InvoiceGridRow>
          rows={rows}
          columns={columns}
          getRowId={({ data }) => data.id}
          pinnedBottomRows={totals}
          quickFilter={search}
          rowClassRules={rowClassRules}
          changes={changes}
          reload={reload}
        />
      ) : null}
    </div>
  )
}
