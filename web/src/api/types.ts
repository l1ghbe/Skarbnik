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
