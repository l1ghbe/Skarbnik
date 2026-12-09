import type { ColTypeDef } from 'ag-grid-community'
import type { Money } from '../api/types'
import { compareAmounts, formatDate, formatMoney } from '../ui/format'

/**
 * Column presets shared by every grid (SPEC §10): money is right-aligned in tabular figures and sorted
 * numerically from its string form; dates are shown dd.MM.yyyy but sort as ISO strings.
 */
export const columnTypes: Record<string, ColTypeDef> = {
  money: {
    cellClass: 'cell-number',
    headerClass: 'header-number',
    valueFormatter: ({ value }: { value: Money | null | undefined }) => (value ? formatMoney(value) : ''),
    comparator: (a: Money | null | undefined, b: Money | null | undefined) =>
      compareAmounts(a?.amount ?? '0.00', b?.amount ?? '0.00'),
    filter: false,
  },
  date: {
    valueFormatter: ({ value }: { value: string | null | undefined }) => formatDate(value),
    width: 120,
  },
  integer: {
    cellClass: 'cell-number',
    headerClass: 'header-number',
    width: 110,
  },
}
