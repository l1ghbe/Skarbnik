import { useQuery } from '@tanstack/react-query'
import { api, unwrap } from './client'
import type { Currency, InvoiceDirection, InvoiceRow, InvoiceStatus, InvoiceTotals } from './types'

export function useDashboard() {
  return useQuery({
    queryKey: ['dashboard'],
    queryFn: async ({ signal }) => unwrap(await api.GET('/api/v1/dashboard', { signal })),
  })
}

/** Whether the demo event generator runs, so simulated events can be labelled (SPEC F9). */
export function useDemoStatus() {
  return useQuery({
    queryKey: ['demo-status'],
    queryFn: async ({ signal }) => unwrap(await api.GET('/api/v1/demo', { signal })),
    staleTime: Infinity,
  })
}

export function useFxExposure() {
  return useQuery({
    queryKey: ['fx-exposure'],
    queryFn: async ({ signal }) => unwrap(await api.GET('/api/v1/fx/exposure', { signal })),
  })
}

export interface InvoiceFilters {
  direction?: InvoiceDirection
  status?: InvoiceStatus
  currency?: Currency
}

/** The API's hard page-size limit (SPEC §9); the grid loads every page of the filtered set. */
export const MaxPageSize = 1000

export interface InvoiceSet {
  rows: InvoiceRow[]
  totals: InvoiceTotals
}

export async function fetchAllInvoices(filters: InvoiceFilters, signal?: AbortSignal): Promise<InvoiceSet> {
  const rows: InvoiceRow[] = []
  for (let page = 1; ; page++) {
    const result = unwrap(
      await api.GET('/api/v1/invoices', {
        params: { query: { ...filters, page, pageSize: MaxPageSize } },
        signal,
      }),
    )
    rows.push(...result.items)
    if (rows.length >= result.totalCount || result.items.length === 0) {
      return { rows, totals: result.totals }
    }
  }
}

export function useInvoices(filters: InvoiceFilters) {
  return useQuery({
    queryKey: ['invoices', filters],
    queryFn: ({ signal }) => fetchAllInvoices(filters, signal),
  })
}
