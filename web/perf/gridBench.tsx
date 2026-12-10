// Grid benchmark (SPEC §12): the real invoices grid — same DataGrid, columns, theme and live-change path
// (GridStream → applyTransactionAsync → flashCells) — fed with synthetic rows at a fixed update rate.
// Query: ?rows=10000&rate=50 (row updates per second). Progress is exposed on window.bench for the measuring script.
import { StrictMode, useMemo } from 'react'
import { createRoot } from 'react-dom/client'
import '../src/index.css'
import { columns, rowClassRules } from '../src/features/invoices/invoiceColumns'
import type { InvoiceGridRow } from '../src/features/invoices/invoiceGrid'
import { DataGrid } from '../src/grid/DataGrid'
import type { RowChange, Subscribe } from '../src/grid/stream'

const params = new URLSearchParams(location.search)
const rowCount = Number(params.get('rows') ?? 10_000)
const rate = Number(params.get('rate') ?? 50)

const counterparties = ['Mazovia Logistics', 'Vistula Foods', 'Kraków Steelworks', 'Baltic Freight', 'Wisła Office Supplies']
const currencies = ['PLN', 'EUR', 'USD'] as const
const statuses = ['Open', 'Paid', 'Cancelled']

// Deterministic, so every run sees the same data.
let seed = 42
function random() {
  seed = (seed * 1_103_515_245 + 12_345) % 2_147_483_648
  return seed / 2_147_483_648
}

function amount(): string {
  return (Math.floor(random() * 10_000_000) / 100).toFixed(2)
}

function makeRow(i: number): InvoiceGridRow {
  const currency = currencies[i % 3]
  const due = new Date(Date.UTC(2026, 0, 1) + Math.floor(random() * 365) * 86_400_000).toISOString().slice(0, 10)
  return {
    id: `bench-${String(i)}`,
    counterparty: counterparties[i % counterparties.length],
    number: `FV/${String(i).padStart(6, '0')}`,
    direction: i % 2 === 0 ? 'AR' : 'AP',
    status: statuses[i % 3],
    amount: { amount: amount(), currency },
    amountPln: { amount: amount(), currency: 'PLN' },
    issueDate: due,
    dueDate: due,
    daysOverdue: i % 4 === 0 ? Math.floor(random() * 60) : null,
    isTotal: false,
  }
}

const rows = Array.from({ length: rowCount }, (_, i) => makeRow(i))
const latest = new Map(rows.map((r) => [r.id, r]))

const bench = { rows: rowCount, rate, sent: 0, startedAt: 0 }
;(window as unknown as { bench: typeof bench }).bench = bench

// One change every 1000/rate ms, the way pushes arrive: a payment changes the amount, status and overdue days.
const changes: Subscribe<RowChange<InvoiceGridRow>[]> = (listener) => {
  bench.startedAt = performance.now()
  const timer = setInterval(() => {
    const id = `bench-${String(Math.floor(random() * rowCount))}`
    const before = latest.get(id)
    if (!before) return
    const row: InvoiceGridRow = {
      ...before,
      amountPln: { amount: amount(), currency: 'PLN' },
      status: statuses[Math.floor(random() * 3)],
      daysOverdue: random() < 0.3 ? Math.floor(random() * 60) : null,
    }
    latest.set(id, row)
    bench.sent++
    listener([{ id, row }])
  }, 1000 / rate)
  return () => {
    clearInterval(timer)
  }
}

export function Bench() {
  const initial = useMemo(() => rows, [])
  return (
    <DataGrid<InvoiceGridRow>
      rows={initial}
      columns={columns}
      getRowId={({ data }) => data.id}
      rowClassRules={rowClassRules}
      changes={changes}
      reload={() => undefined}
    />
  )
}

const root = document.getElementById('root')
if (root) {
  createRoot(root).render(
    <StrictMode>
      <Bench />
    </StrictMode>,
  )
}
