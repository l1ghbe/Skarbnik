import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, unwrap } from './client'
import type { AlertStatus, Currency, InvoiceDirection, InvoiceRow, InvoiceStatus, InvoiceTotals } from './types'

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

/** Totals over the whole filtered set: the API computes them for any page, so one row is enough to ask. */
export async function fetchInvoiceTotals(filters: InvoiceFilters, signal?: AbortSignal): Promise<InvoiceTotals> {
  const result = unwrap(await api.GET('/api/v1/invoices', { params: { query: { ...filters, page: 1, pageSize: 1 } }, signal }))
  return result.totals
}

/** Fresh totals after a live change; fetched only on demand (`refetch`), the initial ones come with the rows. */
export function useInvoiceTotals(filters: InvoiceFilters) {
  return useQuery({
    queryKey: ['invoice-totals', filters],
    queryFn: ({ signal }) => fetchInvoiceTotals(filters, signal),
    enabled: false,
  })
}

export function useInvoices(filters: InvoiceFilters) {
  return useQuery({
    queryKey: ['invoices', filters],
    queryFn: ({ signal }) => fetchAllInvoices(filters, signal),
  })
}

/** Limit rules with their current evaluation (SPEC F4). */
export function useLimits() {
  return useQuery({
    queryKey: ['limits'],
    queryFn: async ({ signal }) => unwrap(await api.GET('/api/v1/limits', { signal })),
  })
}

/** Most alerts a screen asks for at once (the API's hard maximum page size). */
export const MaxAlertsPage = 200

/** Active alerts (Open and Acknowledged) when no status is given; `Resolved` for history. */
export function useAlerts(status?: AlertStatus, pageSize = MaxAlertsPage) {
  return useQuery({
    queryKey: ['alerts', status ?? 'active', pageSize],
    queryFn: async ({ signal }) =>
      unwrap(await api.GET('/api/v1/alerts', { params: { query: { status, pageSize } }, signal })),
  })
}

export function useAcknowledgeAlert() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, comment }: { id: string; comment: string }) =>
      unwrap(await api.POST('/api/v1/alerts/{id}/acknowledge', { params: { path: { id } }, body: { comment } })),
    onSettled: () => client.invalidateQueries({ queryKey: ['alerts'] }),
  })
}

/** Open alerts waiting for someone, for the navigation badge (kept fresh by the AlertChanged push). */
export function useOpenAlertCount(): number {
  const active = useAlerts()
  return active.data?.items.filter((a) => a.status === 'Open').length ?? 0
}

/** FX shock what-if (SPEC F5): a stateless calculation, so any role may run it; nothing is cached as server state. */
export function useFxShock() {
  return useMutation({
    mutationFn: async (shocks: Record<string, number>) =>
      unwrap(await api.POST('/api/v1/scenarios/fx-shock', { body: { shocks } })),
  })
}
