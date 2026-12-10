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
export type Alert = Schemas['AlertDto']
export type AlertStatus = Schemas['AlertStatus']
export type LimitRule = Schemas['LimitRuleDto']
export type LimitUnit = Schemas['LimitUnit']
export type LimitStatus = Schemas['LimitStatus']
export type FxShockResult = Schemas['FxShockResponse']
export type ScenarioView = Schemas['ScenarioView']

// Hub messages (/hubs/risk). They are not REST responses, so OpenAPI does not describe them; these mirror
// InvoicesChangedMessage in the API (src/Modules/Corporate/Api/Contracts.cs).
export interface InvoicesChangedMessage {
  added: InvoiceRow[]
  updated: InvoiceRow[]
  removed: string[]
  source: string
  description: string
  occurredAt: string
}

/** An alert, as `GET /alerts` returns it and as the hub pushes it (both are the API's AlertDto). */
export type AlertMessage = Alert
