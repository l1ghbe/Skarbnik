import { describe, expect, it } from 'vitest'
import type { InvoiceRow, InvoicesChangedMessage } from '../../api/types'
import { routeDelta, toGridRow, totalsRows } from './invoiceGrid'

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

const invoice = (id: string, status: InvoiceRow['status'], currency: 'PLN' | 'EUR' = 'PLN'): InvoiceRow => ({
  id, counterpartyId: 'c', counterpartyName: 'Customer', number: `N-${id}`, direction: 'AR', status,
  amount: { amount: '10.00', currency }, amountPln: { amount: '10.00', currency: 'PLN' },
  issueDate: '2026-11-01', dueDate: '2026-12-01', paidDate: null, daysOverdue: 0,
})

const pushed = (part: Partial<InvoicesChangedMessage>): InvoicesChangedMessage => ({
  added: [], updated: [], removed: [], source: 'demo-generator', description: '', occurredAt: '', ...part,
})

describe('routing pushed invoices through the toolbar filters', () => {
  it('shows a new or changed invoice that matches the filters', () => {
    const changes = routeDelta(pushed({ added: [invoice('a', 'Open')], updated: [invoice('b', 'Open')] }), { status: 'Open' })

    expect(changes.map((c) => [c.id, c.row?.status])).toEqual([['a', 'Open'], ['b', 'Open']])
  })

  it('takes an invoice out of the grid once it no longer matches, e.g. paid while showing open ones', () => {
    const changes = routeDelta(pushed({ updated: [invoice('a', 'Paid')] }), { status: 'Open' })

    expect(changes).toEqual([{ id: 'a', row: null }])
  })

  it('brings an invoice into a grid it now matches', () => {
    const changes = routeDelta(pushed({ updated: [invoice('a', 'Paid')] }), { status: 'Paid' })

    expect(changes[0]?.row?.status).toBe('Paid')
  })

  it('filters by the invoice currency and removes deleted invoices', () => {
    const changes = routeDelta(pushed({ added: [invoice('a', 'Open', 'EUR')], removed: ['z'] }), { currency: 'PLN' })

    expect(changes).toEqual([{ id: 'a', row: null }, { id: 'z', row: null }])
  })
})
