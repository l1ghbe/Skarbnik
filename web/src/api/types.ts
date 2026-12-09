// Friendly names for the generated API types (src/api/schema.d.ts, from src/Api/openapi/v1.json).
import type { components } from './schema'

type Schemas = components['schemas']

export type Money = Schemas['MoneyDto']
export type Currency = Schemas['Currency']
export type InvoiceDirection = Schemas['InvoiceDirection']
export type InvoiceStatus = Schemas['InvoiceStatus']
export type Dashboard = Schemas['DashboardResponse']
export type ForecastWeek = Schemas['ForecastWeekDto']
export type InvoicePage = Schemas['InvoicePageDto']
export type InvoiceRow = Schemas['InvoiceRowDto']
export type InvoiceTotals = Schemas['InvoiceTotalsDto']
export type FxExposure = Schemas['FxExposureResponse']
export type FxExposureRow = Schemas['FxExposureRowDto']
export type Me = Schemas['MeResponse']
export type DemoStatus = Schemas['DemoStatusResponse']

// Hub messages (/hubs/risk). They are not REST responses, so OpenAPI does not describe them; these mirror
// InvoicesChangedMessage and AlertDto in the API (src/Modules/Corporate/Api/Contracts.cs, Core AlertDto).
export interface InvoicesChangedMessage {
  added: InvoiceRow[]
  updated: InvoiceRow[]
  removed: string[]
  source: string
  description: string
  occurredAt: string
}

export interface AlertMessage {
  id: string
  ruleId: string
  ruleType: 'CustomerConcentration' | 'MinForecastCash'
  ruleName: string
  unit: 'BasisPoints' | 'PlnMinor'
  scopeKey: string
  scopeLabel: string
  severity: 'Warning' | 'Breach'
  status: 'Open' | 'Acknowledged' | 'Resolved'
  observedValue: number
  warningThreshold: number
  breachThreshold: number
  openedAt: string
  updatedAt: string
  acknowledgedAt: string | null
  acknowledgementComment: string | null
  resolvedAt: string | null
}
