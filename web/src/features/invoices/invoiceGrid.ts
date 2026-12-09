import type { InvoiceFilters } from '../../api/queries'
import type { InvoiceRow, InvoiceTotals, InvoicesChangedMessage, Money } from '../../api/types'
import type { RowChange } from '../../grid/stream'

/** One grid row: an invoice, or a server-computed totals row pinned at the bottom (SPEC §8.1). */
export interface InvoiceGridRow {
  id: string
  counterparty: string
  number: string
  direction: string
  status: string
  amount: Money | null
  amountPln: Money
  issueDate: string
  dueDate: string
  daysOverdue: number | null
  isTotal: boolean
}

export function toGridRow(row: InvoiceRow): InvoiceGridRow {
  return {
    id: row.id,
    counterparty: row.counterpartyName,
    number: row.number,
    direction: row.direction,
    status: row.status,
    amount: row.amount,
    amountPln: row.amountPln,
    issueDate: row.issueDate,
    dueDate: row.dueDate,
    daysOverdue: row.daysOverdue,
    isTotal: false,
  }
}

/** Totals come from the server for the whole filtered set; the frontend only lays them out. */
export function totalsRows(totals: InvoiceTotals): InvoiceGridRow[] {
  const total = (id: string, label: string, amountPln: Money): InvoiceGridRow => ({
    id,
    counterparty: label,
    number: '',
    direction: '',
    status: '',
    amount: null,
    amountPln,
    issueDate: '',
    dueDate: '',
    daysOverdue: null,
    isTotal: true,
  })
  return [
    total('total-receivables', `Receivables (excl. cancelled) · ${String(totals.count)} invoices`, totals.receivables),
    total('total-payables', 'Payables (excl. cancelled)', totals.payables),
    total('total-overdue', `Overdue receivables · ${String(totals.overdueCount)} overdue invoices`, totals.overdueReceivables),
  ]
}

/** The toolbar filters, applied on the client to pushed rows exactly as the API applies them to a request. */
export function matchesFilters(row: InvoiceRow, filters: InvoiceFilters): boolean {
  return (
    (filters.direction === undefined || row.direction === filters.direction) &&
    (filters.status === undefined || row.status === filters.status) &&
    (filters.currency === undefined || row.amount.currency === filters.currency)
  )
}

/**
 * What a pushed invoice change means for the grid under the current filters: a row that still matches is shown
 * as it is now; one that no longer matches (say, paid while the grid shows open invoices) leaves the grid.
 */
export function routeDelta(message: InvoicesChangedMessage, filters: InvoiceFilters): RowChange<InvoiceGridRow>[] {
  return [
    ...[...message.added, ...message.updated].map((row) => ({
      id: row.id,
      row: matchesFilters(row, filters) ? toGridRow(row) : null,
    })),
    ...message.removed.map((id) => ({ id, row: null })),
  ]
}
