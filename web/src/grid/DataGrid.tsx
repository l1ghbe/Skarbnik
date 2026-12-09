import {
  CellStyleModule,
  ClientSideRowModelModule,
  ColumnApiModule,
  ModuleRegistry,
  PinnedRowModule,
  QuickFilterModule,
  RowStyleModule,
  colorSchemeDark,
  themeQuartz,
  type ColDef,
  type GetRowIdFunc,
  type RowClassRules,
} from 'ag-grid-community'
import { AgGridReact } from 'ag-grid-react'
import { usePrefersDark } from '../ui/usePrefersDark'
import { columnTypes } from './columnTypes'

// AG Grid Community only (SPEC §8.1). Registering just the modules we use keeps the chunk small.
ModuleRegistry.registerModules([
  ClientSideRowModelModule,
  QuickFilterModule,
  PinnedRowModule,
  RowStyleModule,
  CellStyleModule,
  ColumnApiModule,
])

const lightTheme = themeQuartz.withParams({ fontFamily: 'inherit', fontSize: 13 })
const darkTheme = lightTheme.withPart(colorSchemeDark)

interface DataGridProps<Row> {
  rows: Row[]
  columns: ColDef<Row>[]
  getRowId: GetRowIdFunc<Row>
  pinnedBottomRows?: Row[]
  quickFilter?: string
  rowClassRules?: RowClassRules<Row>
}

/** Thin wrapper over AG Grid with the shared column types, theme and stable row ids. */
export function DataGrid<Row>({ rows, columns, getRowId, pinnedBottomRows, quickFilter, rowClassRules }: DataGridProps<Row>) {
  const dark = usePrefersDark()
  return (
    <div className="grid">
      <AgGridReact<Row>
        theme={dark ? darkTheme : lightTheme}
        rowData={rows}
        columnDefs={columns}
        columnTypes={columnTypes}
        defaultColDef={{ sortable: true, resizable: true }}
        getRowId={getRowId}
        pinnedBottomRowData={pinnedBottomRows}
        quickFilterText={quickFilter}
        rowClassRules={rowClassRules}
        animateRows={false}
      />
    </div>
  )
}
