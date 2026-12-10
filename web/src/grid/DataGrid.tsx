import {
  CellStyleModule,
  ClientSideRowModelApiModule,
  ClientSideRowModelModule,
  ColumnApiModule,
  HighlightChangesModule,
  ModuleRegistry,
  PinnedRowModule,
  QuickFilterModule,
  RowApiModule,
  RowStyleModule,
  ValidationModule,
  themeQuartz,
  type ColDef,
  type GetRowIdFunc,
  type GridApi,
  type RowClassRules,
} from 'ag-grid-community'
import { AgGridReact } from 'ag-grid-react'
import { useEffect, useState } from 'react'
import { columnTypes } from './columnTypes'
import { GridStream, type RowChange, type Subscribe } from './stream'

// AG Grid Community only (SPEC §8.1). Registering just the modules we use keeps the chunk small.
ModuleRegistry.registerModules([
  ClientSideRowModelModule,
  QuickFilterModule,
  PinnedRowModule,
  RowStyleModule,
  CellStyleModule,
  ColumnApiModule,
  HighlightChangesModule, // flashCells for live changes
  ClientSideRowModelApiModule, // applyTransactionAsync, flushAsyncTransactions for live changes
  RowApiModule, // getRowNode for live changes
])
// Full error messages while developing; production builds drop this (import.meta.env.DEV is false there).
if (import.meta.env.DEV) {
  ModuleRegistry.registerModules([ValidationModule])
}

// One theme for light and dark: every colour is a design token, so switching the class on <html> restyles the grid.
const theme = themeQuartz.withParams({
  fontFamily: 'inherit',
  fontSize: 13,
  backgroundColor: 'var(--card)',
  foregroundColor: 'var(--foreground)',
  textColor: 'var(--foreground)',
  subtleTextColor: 'var(--muted-foreground)',
  accentColor: 'var(--primary)',
  borderColor: 'var(--border)',
  chromeBackgroundColor: 'var(--card)',
  headerBackgroundColor: 'var(--card)',
  headerTextColor: 'var(--muted-foreground)',
  headerFontWeight: 500,
  rowHoverColor: 'var(--accent)',
  oddRowBackgroundColor: 'var(--card)',
  wrapperBorderRadius: 'var(--radius)',
  borderRadius: 'var(--radius-md)',
  rowBorder: { color: 'var(--border)' },
  columnBorder: false,
  headerColumnBorder: false,
  headerHeight: 40,
  rowHeight: 40,
  spacing: 6,
})

interface DataGridProps<Row> {
  rows: Row[]
  columns: ColDef<Row>[]
  getRowId: GetRowIdFunc<Row>
  pinnedBottomRows?: Row[]
  quickFilter?: string
  rowClassRules?: RowClassRules<Row>
  /** Live row changes, applied as transactions so sort, filter and scroll stay where the user left them. */
  changes?: Subscribe<RowChange<Row>[]>
  /** Reloads the rows; used when the tab was hidden for so long that replaying the backlog makes no sense. */
  reload?: () => void
}

/** Live changes wait at most this long, so a burst becomes one transaction and one repaint. */
const BatchMillis = 100
/** More pending rows than this while the tab is hidden: reload on return instead of replaying them. */
const MaxPendingWhileHidden = 500

function useGridStream<Row>(api: GridApi<Row> | null, changes?: Subscribe<RowChange<Row>[]>, reload?: () => void) {
  useEffect(() => {
    if (!api || !changes) {
      return
    }
    const stream = new GridStream<Row>(
      {
        settle: () => {
          api.flushAsyncTransactions()
        },
        current: (id) => api.getRowNode(id)?.data,
        apply: (transaction) => {
          api.applyTransactionAsync(transaction, (result) => {
            api.flashCells({ rowNodes: [...result.add, ...result.update] })
          })
        },
      },
      {
        isHidden: () => document.hidden,
        batchMillis: BatchMillis,
        maxPending: MaxPendingWhileHidden,
        reload: () => reload?.(),
      },
    )
    const unsubscribe = changes((c) => {
      stream.receive(c)
    })
    const onVisibility = () => {
      if (!document.hidden) {
        stream.resume()
      }
    }
    document.addEventListener('visibilitychange', onVisibility)
    return () => {
      unsubscribe()
      document.removeEventListener('visibilitychange', onVisibility)
      stream.dispose()
    }
  }, [api, changes, reload])
}

/** Thin wrapper over AG Grid with the shared column types, theme, stable row ids and optional live changes. */
export function DataGrid<Row>({
  rows,
  columns,
  getRowId,
  pinnedBottomRows,
  quickFilter,
  rowClassRules,
  changes,
  reload,
}: DataGridProps<Row>) {
  const [api, setApi] = useState<GridApi<Row> | null>(null)
  useGridStream(api, changes, reload)
  return (
    <div className="data-grid">
      <AgGridReact<Row>
        theme={theme}
        rowData={rows}
        columnDefs={columns}
        columnTypes={columnTypes}
        defaultColDef={{ sortable: true, resizable: true }}
        getRowId={getRowId}
        pinnedBottomRowData={pinnedBottomRows}
        quickFilterText={quickFilter}
        rowClassRules={rowClassRules}
        animateRows={false}
        onGridReady={({ api }) => {
          setApi(api)
        }}
      />
    </div>
  )
}
