import type { InvoiceRow, InvoiceTotals, Money } from '../../api/types'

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
