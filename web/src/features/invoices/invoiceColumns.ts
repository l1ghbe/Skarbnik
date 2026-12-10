import type { ColDef, RowClassRules } from 'ag-grid-community'
import { DirectionCell, OverdueCell, StatusCell } from './invoiceCells'
import type { InvoiceGridRow } from './invoiceGrid'

/** Columns of the receivables & payables grid; shared with the grid benchmark (web/perf) so it measures the real grid. */
export const columns: ColDef<InvoiceGridRow>[] = [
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

export const rowClassRules: RowClassRules<InvoiceGridRow> = {
  'row-overdue': ({ data }) => (data?.daysOverdue ?? 0) > 0,
  'row-total': ({ data }) => data?.isTotal === true,
}
