import type { ColDef, RowClassRules } from 'ag-grid-community'
import { useMemo, useState } from 'react'
import { useInvoices, type InvoiceFilters } from '../../api/queries'
import { DataGrid } from '../../grid/DataGrid'
import { LoadError, Loading } from '../../ui/Status'
import { toGridRow, totalsRows, type InvoiceGridRow } from './invoiceGrid'

const columns: ColDef<InvoiceGridRow>[] = [
  { field: 'counterparty', headerName: 'Counterparty', flex: 2, minWidth: 220 },
  { field: 'number', headerName: 'Invoice no.', width: 150 },
  { field: 'direction', headerName: 'Dir.', width: 80 },
  { field: 'amount', headerName: 'Amount', type: 'money', width: 160 },
  { field: 'amountPln', headerName: 'Amount (PLN)', type: 'money', width: 170 },
  { field: 'issueDate', headerName: 'Issued', type: 'date' },
  { field: 'dueDate', headerName: 'Due', type: 'date', sort: 'asc' },
  {
    field: 'daysOverdue',
    headerName: 'Days overdue',
    type: 'integer',
    valueFormatter: ({ value }: { value: number | null | undefined }) => (value ? String(value) : ''),
  },
  { field: 'status', headerName: 'Status', width: 110 },
]

const rowClassRules: RowClassRules<InvoiceGridRow> = {
  'row-overdue': ({ data }) => (data?.daysOverdue ?? 0) > 0,
  'row-total': ({ data }) => data?.isTotal === true,
}

type Option<T> = readonly [label: string, value: T | undefined]

const directions: Option<InvoiceFilters['direction']>[] = [['All', undefined], ['Receivables', 'AR'], ['Payables', 'AP']]
const statuses: Option<InvoiceFilters['status']>[] = [['All', undefined], ['Open', 'Open'], ['Paid', 'Paid'], ['Cancelled', 'Cancelled']]
const currencies: Option<InvoiceFilters['currency']>[] = [['All', undefined], ['PLN', 'PLN'], ['EUR', 'EUR'], ['USD', 'USD']]

function Segmented<T>({ label, options, value, onChange }: {
  label: string
  options: Option<T>[]
  value: T | undefined
  onChange: (value: T | undefined) => void
}) {
  return (
    <fieldset className="segmented">
      <legend>{label}</legend>
      {options.map(([text, option]) => (
        <button key={text} type="button" aria-pressed={option === value} onClick={() => { onChange(option) }}>
          {text}
        </button>
      ))}
    </fieldset>
  )
}

/** Receivables & payables (SPEC F2). Toolbar filters run on the server, so the totals always match them. */
export function InvoicesPage() {
  const [filters, setFilters] = useState<InvoiceFilters>({ status: 'Open' })
  const [search, setSearch] = useState('')
  const invoices = useInvoices(filters)

  const rows = useMemo(() => invoices.data?.rows.map(toGridRow) ?? [], [invoices.data])
  const totals = useMemo(() => (invoices.data ? totalsRows(invoices.data.totals) : []), [invoices.data])

  return (
    <div className="page page--fill">
      <header className="page__header">
        <h1>Receivables &amp; payables</h1>
      </header>
      <div className="toolbar">
        <Segmented label="Direction" options={directions} value={filters.direction} onChange={(direction) => { setFilters({ ...filters, direction }) }} />
        <Segmented label="Status" options={statuses} value={filters.status} onChange={(status) => { setFilters({ ...filters, status }) }} />
        <Segmented label="Currency" options={currencies} value={filters.currency} onChange={(currency) => { setFilters({ ...filters, currency }) }} />
        <label className="search">
          Search
          <input type="search" value={search} onChange={(e) => { setSearch(e.target.value) }} placeholder="Counterparty, number…" />
        </label>
      </div>
      {search ? <p className="note">Totals below cover the toolbar filters, not the search text.</p> : null}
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
        />
      ) : null}
    </div>
  )
}
