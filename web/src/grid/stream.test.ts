import type { RowDataTransaction } from 'ag-grid-community'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ChangeBuffer, GridStream, toTransaction, type StreamTarget } from './stream'

interface Row {
  id: string
  v: number
}

const row = (id: string, v = 1): Row => ({ id, v })

describe('change buffer', () => {
  it('keeps only the latest change per row', () => {
    const buffer = new ChangeBuffer<Row>()
    buffer.push([{ id: 'a', row: row('a', 1) }, { id: 'b', row: row('b') }])
    buffer.push([{ id: 'a', row: null }])

    expect(buffer.take()).toEqual([{ id: 'a', row: null }, { id: 'b', row: row('b') }])
    expect(buffer.size).toBe(0)
  })
})

describe('to transaction', () => {
  const held = new Map([['known', row('known', 1)]])
  const current = (id: string) => held.get(id)

  it('adds unknown rows, updates known ones and removes only rows the grid holds', () => {
    const tx = toTransaction<Row>(
      [
        { id: 'new', row: row('new') },
        { id: 'known', row: row('known', 2) },
        { id: 'gone', row: null },
      ],
      current,
    )

    expect(tx).toEqual({ add: [row('new')], update: [row('known', 2)], remove: [] })
  })

  it('removes a held row by the object the grid has', () => {
    expect(toTransaction<Row>([{ id: 'known', row: null }], current).remove).toEqual([row('known', 1)])
  })
})

describe('grid stream', () => {
  let hidden: boolean
  let rows: Map<string, Row>
  let applied: RowDataTransaction<Row>[]
  let reload: ReturnType<typeof vi.fn<() => void>>

  const target: StreamTarget<Row> = {
    settle: () => undefined,
    current: (id) => rows.get(id),
    apply: (tx) => {
      applied.push(tx)
      for (const r of tx.add ?? []) rows.set(r.id, r)
      for (const r of tx.update ?? []) rows.set(r.id, r)
      for (const r of tx.remove ?? []) rows.delete(r.id)
    },
  }

  const stream = () => new GridStream(target, { isHidden: () => hidden, batchMillis: 100, maxPending: 3, reload })

  beforeEach(() => {
    vi.useFakeTimers()
    hidden = false
    rows = new Map()
    applied = []
    reload = vi.fn<() => void>()
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('sends changes that arrive close together as one transaction', () => {
    const s = stream()
    s.receive([{ id: 'a', row: row('a') }])
    s.receive([{ id: 'b', row: row('b') }])
    expect(applied).toHaveLength(0)

    vi.advanceTimersByTime(100)

    expect(applied).toEqual([{ add: [row('a'), row('b')], update: [], remove: [] }])
  })

  it('turns a second push for the same row into an update, not a duplicate', () => {
    const s = stream()
    s.receive([{ id: 'a', row: row('a', 1) }])
    vi.advanceTimersByTime(100)
    s.receive([{ id: 'a', row: row('a', 2) }])
    vi.advanceTimersByTime(100)

    expect(applied[1]).toEqual({ add: [], update: [row('a', 2)], remove: [] })
    expect(rows.size).toBe(1)
  })

  it('waits while the tab is hidden and applies everything once it is back', () => {
    const s = stream()
    hidden = true
    s.receive([{ id: 'a', row: row('a') }])
    s.receive([{ id: 'a', row: row('a', 2) }])
    vi.advanceTimersByTime(1000)
    expect(applied).toHaveLength(0)

    hidden = false
    s.resume()

    expect(applied).toEqual([{ add: [row('a', 2)], update: [], remove: [] }])
  })

  it('reloads on return instead of replaying a large backlog', () => {
    const s = stream()
    hidden = true
    s.receive(['a', 'b', 'c', 'd'].map((id) => ({ id, row: row(id) })))
    s.receive([{ id: 'e', row: row('e') }])

    hidden = false
    s.resume()

    expect(reload).toHaveBeenCalledOnce()
    expect(applied).toHaveLength(0)
  })

  it('sends nothing for a change that does not touch the grid', () => {
    const s = stream()
    s.receive([{ id: 'never-shown', row: null }])
    vi.advanceTimersByTime(100)

    expect(applied).toHaveLength(0)
  })
})
