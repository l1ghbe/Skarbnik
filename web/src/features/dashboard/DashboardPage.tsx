import { ArrowRight, BellRing, CalendarClock, Hourglass, Landmark, TrendingDown } from 'lucide-react'
import { lazy, Suspense } from 'react'
import { Link } from 'react-router'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { useAlerts, useDashboard, useFxExposure, useLimits } from '../../api/queries'
import type { Alert, FxExposure, LimitRule } from '../../api/types'
import { amountChange, formatChange, formatDate, formatLimitValue, formatMoney, formatRunway } from '../../ui/format'
import { LimitStatusBadge } from '../../ui/LimitStatusBadge'
import { PageHeader } from '../../ui/PageHeader'
import { Sparkline } from '../../ui/Sparkline'
import { LoadError } from '../../ui/Status'
import { KpiCard } from './KpiCard'

// The chart library is loaded separately so the first screen stays within the JS budget (SPEC §12).
const ForecastChart = lazy(() => import('./ForecastChart').then((m) => ({ default: m.ForecastChart })))

function DashboardSkeleton() {
  return (
    <div role="status" className="space-y-6">
      <span className="sr-only">Loading the dashboard…</span>
      <Skeleton className="h-8 w-48" />
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {[0, 1, 2, 3].map((i) => <Skeleton key={i} className="h-36 rounded-xl" />)}
      </div>
      <Skeleton className="h-96 rounded-xl" />
    </div>
  )
}

/** The breach line of the minimum-cash rule, in PLN, for the chart (null while limits load or if the rule is off). */
function cashBreachPln(rules: LimitRule[] | undefined): number | null {
  const rule = rules?.find((r) => r.type === 'MinForecastCash' && r.enabled)
  return rule ? rule.breachThreshold / 100 : null
}

function ExposureCard({ exposure }: { exposure: FxExposure | undefined }) {
  const rows = exposure?.rows ?? []
  const largest = Math.max(1, ...rows.map((r) => Math.abs(Number(r.netPln.amount))))
  const table = rows.at(0)
  return (
    <Card aria-label="Net FX exposure">
      <CardHeader>
        <div className="space-y-1">
          <CardTitle>Net FX exposure</CardTitle>
          <CardDescription>
            {table ? `NBP table ${table.tableNo} of ${formatDate(table.tableDate)}` : 'Open invoices and cash per currency'}
          </CardDescription>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        {exposure ? null : <Skeleton className="h-16" />}
        {rows.map((r) => {
          const share = (Math.abs(Number(r.netPln.amount)) / largest) * 100
          const short = r.netPln.amount.startsWith('-')
          return (
            <div key={r.currency} className="space-y-1.5">
              <div className="flex items-baseline justify-between gap-3 text-sm">
                <span className="flex items-center gap-2 font-medium">
                  <span className="rounded-md bg-muted px-1.5 py-0.5 font-mono text-xs">{r.currency}</span>
                  <span className="text-xs text-muted-foreground">at {r.midRate}</span>
                </span>
                <span className="text-sm font-semibold tabular-nums">{formatMoney(r.netPln)}</span>
              </div>
              <div className="h-1.5 overflow-hidden rounded-full bg-muted">
                <div className={cn('h-full rounded-full', short ? 'bg-warning' : 'bg-chart-1')} style={{ width: `${share.toFixed(1)}%` }} />
              </div>
            </div>
          )
        })}
      </CardContent>
    </Card>
  )
}

function AlertsCard({ alerts }: { alerts: Alert[] | undefined }) {
  return (
    <Card aria-label="Active alerts">
      <CardHeader>
        <div className="space-y-1">
          <CardTitle>Active alerts</CardTitle>
          <CardDescription>Raised by the limit engine, updated live</CardDescription>
        </div>
        <Link to="/limits" className="inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline">
          All limits <ArrowRight className="size-3" aria-hidden="true" />
        </Link>
      </CardHeader>
      <CardContent>
        {alerts ? null : <Skeleton className="h-16" />}
        {alerts?.length === 0 ? <p className="text-sm text-muted-foreground">Every limit is within bounds.</p> : null}
        <ul className="divide-y">
          {alerts?.slice(0, 4).map((a) => (
            <li key={a.id} className="flex items-center justify-between gap-3 py-2.5 first:pt-0 last:pb-0">
              <div className="min-w-0">
                <p className="truncate text-sm font-medium">{a.ruleName}</p>
                <p className="truncate text-xs text-muted-foreground">
                  {a.scopeKey === 'company' ? 'Company-wide' : a.scopeLabel} · now {formatLimitValue(a.observedValue, a.unit)}
                </p>
              </div>
              <LimitStatusBadge status={a.severity} />
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  )
}

/** Dashboard (SPEC F1): key figures, the 13-week forecast, FX exposure and alerts — every number comes from the API as is. */
export function DashboardPage() {
  const dashboard = useDashboard()
  const exposure = useFxExposure()
  const limits = useLimits()
  const alerts = useAlerts()

  if (dashboard.isPending) {
    return <DashboardSkeleton />
  }
  if (dashboard.isError) {
    return <LoadError what="the dashboard" error={dashboard.error} />
  }

  const d = dashboard.data
  const closing = d.forecast.map((w) => Number(w.closing.amount))
  const lastWeek = d.forecast.at(-1)
  const toWeek13 = lastWeek ? amountChange(lastWeek.closing.amount, d.cashToday.amount) : ''
  const minimumIsNegative = d.minimumForecastCash.amount.startsWith('-')

  return (
    <div className="flex animate-in flex-col gap-6 duration-500 fade-in slide-in-from-bottom-1">
      <PageHeader
        title="Dashboard"
        description={<span className="inline-flex items-center gap-1.5"><CalendarClock className="size-3.5" aria-hidden="true" /><span>Business date {formatDate(d.asOf)} (Europe/Warsaw)</span></span>}
      />

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <KpiCard label="Cash today" value={formatMoney(d.cashToday)} icon={Landmark} hint="All accounts at the latest NBP rates">
          {lastWeek ? (
            <div className="flex items-end justify-between gap-3">
              <span className="flex flex-col text-xs">
                <span className={cn('font-medium tabular-nums', toWeek13.startsWith('-') ? 'text-warning' : 'text-success')}>{formatChange(toWeek13)}</span>
                <span className="text-muted-foreground">by week 13</span>
              </span>
              <Sparkline points={[Number(d.cashToday.amount), ...closing]} className="h-9 w-28" />
            </div>
          ) : null}
        </KpiCard>
        <KpiCard
          label="13-week minimum cash"
          value={formatMoney(d.minimumForecastCash)}
          icon={TrendingDown}
          hint="Lowest weekly closing balance"
          tone={minimumIsNegative ? 'danger' : 'neutral'}
        >
          {closing.length > 1 ? <Sparkline points={closing} highlightMin className="h-9 w-full" /> : null}
        </KpiCard>
        <KpiCard label="Runway" value={formatRunway(d.runwayMonths)} icon={Hourglass} hint="Cash ÷ average monthly net outflow (3 months)" />
        <KpiCard label="Overdue receivables" value={formatMoney(d.overdueReceivables)} icon={BellRing} tone="warning" hint={
          <Link to="/invoices" className="inline-flex items-center gap-1 font-medium text-primary hover:underline">
            Open the invoices <ArrowRight className="size-3" aria-hidden="true" />
          </Link>
        } />
      </div>

      <div className="grid gap-4 xl:grid-cols-3">
        <Card aria-label="13-week cash forecast" className="xl:col-span-2">
          <CardHeader>
            <div className="space-y-1">
              <CardTitle>13-week cash forecast</CardTitle>
              <CardDescription>Weekly closing balance: open invoices by due date and recurring outflows</CardDescription>
            </div>
          </CardHeader>
          <CardContent className="pt-2">
            <Suspense fallback={<Skeleton className="h-72" />}>
              <ForecastChart weeks={d.forecast} breachPln={cashBreachPln(limits.data?.rules)} />
            </Suspense>
          </CardContent>
        </Card>
        <div className="flex flex-col gap-4">
          <ExposureCard exposure={exposure.data} />
          <AlertsCard alerts={alerts.data?.items} />
        </div>
      </div>
    </div>
  )
}
