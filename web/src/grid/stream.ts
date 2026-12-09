import type { RowDataTransaction } from 'ag-grid-community'

/** One row change from a live push: the row as it is now, or null when it left this view. */
export interface RowChange<Row> {
  id: string
  row: Row | null
}

export type Subscribe<T> = (listener: (value: T) => void) => () => void

/** Pending changes keyed by row id; a later change to the same row replaces the earlier one. */
export class ChangeBuffer<Row> {
  private readonly pending = new Map<string, Row | null>()

  push(changes: readonly RowChange<Row>[]) {
    for (const { id, row } of changes) {
      this.pending.set(id, row)
    }
  }

  get size() {
    return this.pending.size
  }

  take(): RowChange<Row>[] {
    const changes = [...this.pending].map(([id, row]) => ({ id, row }))
    this.pending.clear()
    return changes
  }

  clear() {
    this.pending.clear()
  }
}

/**
 * Turns changes into a grid transaction against what the grid holds now, so a push that repeats what a reload
 * already showed is harmless: a known row is updated rather than added twice, an unknown removal is skipped.
 */
export function toTransaction<Row>(
  changes: readonly RowChange<Row>[],
  current: (id: string) => Row | undefined,
): RowDataTransaction<Row> {
  const add: Row[] = []
  const update: Row[] = []
  const remove: Row[] = []
  for (const { id, row } of changes) {
    const existing = current(id)
    if (row === null) {
      if (existing !== undefined) {
        remove.push(existing)
      }
    } else if (existing === undefined) {
      add.push(row)
    } else {
      update.push(row)
    }
  }
  return { add, update, remove }
}

export interface StreamTarget<Row> {
  /** Applies transactions still queued in the grid, so `current` sees every row sent so far. */
  settle(): void
  current(id: string): Row | undefined
  apply(transaction: RowDataTransaction<Row>): void
}

export interface StreamOptions {
  isHidden: () => boolean
  /** How long changes are collected before one transaction is sent. */
  batchMillis: number
  /** While hidden, more pending rows than this means "reload on return" instead of replaying them. */
  maxPending: number
  reload: () => void
}

/**
 * Feeds live row changes into a grid (SPEC §8.1, step 2.4): changes are batched into one transaction, and while
 * the tab is hidden they wait and are applied once on return. If too many piled up, the view is reloaded instead.
 */
export class GridStream<Row> {
  private readonly buffer = new ChangeBuffer<Row>()
  private timer: ReturnType<typeof setTimeout> | undefined
  private needsReload = false
  private readonly target: StreamTarget<Row>
  private readonly options: StreamOptions

  constructor(target: StreamTarget<Row>, options: StreamOptions) {
    this.target = target
    this.options = options
  }

  receive(changes: readonly RowChange<Row>[]) {
    if (this.needsReload) {
      return // the reload on return will show these too
    }
    this.buffer.push(changes)
    if (this.options.isHidden()) {
      if (this.buffer.size > this.options.maxPending) {
        this.buffer.clear()
        this.needsReload = true
      }
      return
    }
    this.timer ??= setTimeout(() => {
      this.timer = undefined
      this.flush()
    }, this.options.batchMillis)
  }

  /** The tab became visible again. */
  resume() {
    if (this.needsReload) {
      this.needsReload = false
      this.options.reload()
      return
    }
    this.flush()
  }

  dispose() {
    clearTimeout(this.timer)
    this.timer = undefined
    this.buffer.clear()
  }

  private flush() {
    if (this.options.isHidden() || this.buffer.size === 0) {
      return
    }
    this.target.settle()
    const transaction = toTransaction(this.buffer.take(), (id) => this.target.current(id))
    if (transaction.add?.length || transaction.update?.length || transaction.remove?.length) {
      this.target.apply(transaction)
    }
  }
}
