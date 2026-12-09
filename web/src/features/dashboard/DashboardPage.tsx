import { lazy, Suspense } from 'react'
import { useDashboard, useFxExposure } from '../../api/queries'
import { formatDate, formatMoney, formatRunway } from '../../ui/format'
import { LoadError, Loading } from '../../ui/Status'
import { Tile } from '../../ui/Tile'

// The chart library is loaded separately so the first screen stays within the JS budget (SPEC §12).
const ForecastChart = lazy(() => import('./ForecastChart').then((m) => ({ default: m.ForecastChart })))

/** Dashboard (SPEC F1): KPI tiles and the 13-week forecast — every number comes from the API as is. */
export function DashboardPage() {
  const dashboard = useDashboard()
  const exposure = useFxExposure()

  if (dashboard.isPending) {
    return <Loading what="the dashboard" />
  }
  if (dashboard.isError) {
    return <LoadError what="the dashboard" error={dashboard.error} />
  }

  const d = dashboard.data
  const minimumIsNegative = d.minimumForecastCash.amount.startsWith('-')

  return (
    <div className="page">
      <header className="page__header">
        <h1>Dashboard</h1>
        <p className="page__asof">Business date {formatDate(d.asOf)} (Europe/Warsaw)</p>
      </header>
      <div className="tiles">
        <Tile label="Cash today" value={formatMoney(d.cashToday)} hint="All accounts at the latest NBP rates" />
        <Tile
          label="13-week minimum cash"
          value={formatMoney(d.minimumForecastCash)}
          hint="Lowest weekly closing balance"
          tone={minimumIsNegative ? 'warning' : 'neutral'}
        />
        <Tile label="Runway" value={formatRunway(d.runwayMonths)} hint="Cash ÷ average monthly net outflow (3 months)" />
        <Tile label="Overdue receivables" value={formatMoney(d.overdueReceivables)} tone="warning" />
        <Tile
          label="Net FX exposure"
          value={
            exposure.data
              ? exposure.data.rows.map((r) => (
                  <span key={r.currency} className="tile__line">
                    {r.currency}: {formatMoney(r.netPln)}
                  </span>
                ))
              : '…'
          }
          hint={exposure.data?.rows[0] ? `NBP table ${exposure.data.rows[0].tableNo} of ${formatDate(exposure.data.rows[0].tableDate)}` : undefined}
        />
      </div>
      <section className="panel" aria-label="13-week cash forecast">
        <h2>13-week cash forecast</h2>
        <Suspense fallback={<Loading what="the chart" />}>
          <ForecastChart weeks={d.forecast} />
        </Suspense>
      </section>
    </div>
  )
}
