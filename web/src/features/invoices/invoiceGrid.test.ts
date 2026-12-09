import { describe, expect, it } from 'vitest'
import type { InvoiceRow } from '../../api/types'
import { toGridRow, totalsRows } from './invoiceGrid'

describe('invoice grid rows', () => {
  it('maps an API row without changing any amount', () => {
    const row: InvoiceRow = {
      id: '1', counterpartyId: 'c', counterpartyName: 'Customer B', number: 'B-1', direction: 'AR', status: 'Open',
      amount: { amount: '50.00', currency: 'EUR' }, amountPln: { amount: '221.91', currency: 'PLN' },
      issueDate: '2026-11-11', dueDate: '2026-12-11', paidDate: null, daysOverdue: 0,
    }

    expect(toGridRow(row)).toMatchObject({
      id: '1', counterparty: 'Customer B', amount: row.amount, amountPln: row.amountPln, daysOverdue: 0, isTotal: false,
    })
  })

  it('lays out the server totals as pinned rows, unchanged', () => {
    const rows = totalsRows({
      count: 10,
      receivables: { amount: '1924.91', currency: 'PLN' },
      payables: { amount: '700.00', currency: 'PLN' },
      overdueCount: 3,
      overdueReceivables: { amount: '700.00', currency: 'PLN' },
    })

    expect(rows.map((r) => [r.counterparty, r.amountPln.amount])).toEqual([
      ['Receivables (excl. cancelled) · 10 invoices', '1924.91'],
      ['Payables (excl. cancelled)', '700.00'],
      ['Overdue receivables · 3 overdue invoices', '700.00'],
    ])
    expect(rows.every((r) => r.isTotal)).toBe(true)
    expect(new Set(rows.map((r) => r.id)).size).toBe(3) // stable, unique row ids
  })
})
