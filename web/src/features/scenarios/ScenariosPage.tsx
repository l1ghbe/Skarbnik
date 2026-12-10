import { ArrowRight, Calculator, Play, RotateCcw, TrendingDown, TrendingUp } from 'lucide-react'
import { lazy, Suspense, useState, type ReactNode, type SubmitEvent } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input, Label } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { Slider } from '@/components/ui/slider'
import { cn } from '@/lib/utils'
import { ApiError } from '../../api/client'
import { useFxShock } from '../../api/queries'
import type { LimitRule, Money, ScenarioView } from '../../api/types'
import { amountChange, formatChange, formatLimitValue, formatMoney, formatRunway } from '../../ui/format'
import { LimitStatusBadge } from '../../ui/LimitStatusBadge'
import { PageHeader } from '../../ui/PageHeader'
import { ErrorNote } from '../../ui/Status'
import { currencies, presets, sliderValue, toShocks, type ShockInputs } from './shocks'

const ScenarioChart = lazy(() => import('./ScenarioChart').then((m) => ({ default: m.ScenarioChart })))

/** A change as a coloured chip: amber when the figure falls, green when it rises, a dash when it does not move. */
function Change({ after, before }: { after: Money; before: Money }) {
  const change = amountChange(after.amount, before.amount)
  const down = change.startsWith('-')
  const up = change.startsWith('+')
  if (!down && !up) {
    return <span className="text-xs text-muted-foreground">no change</span>
  }
  const Icon = down ? TrendingDown : TrendingUp
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 text-xs font-medium whitespace-nowrap tabular-nums', down ? 'bg-warning/10 text-warning' : 'bg-success/10 text-success')}>
      <Icon className="size-3" aria-hidden="true" />
      <span>{formatChange(change)}</span>
    </span>
  )
}

function Compare({ label, before, after, change }: { label: string; before: string; after: string; change?: ReactNode }) {
  return (
    <Card aria-label={label} className="p-5">
      <h3 className="text-[13px] font-medium text-muted-foreground">{label}</h3>
      <p className="mt-3 text-2xl leading-none font-semibold tracking-tight tabular-nums">{after}</p>
      <div className="mt-2.5 flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
        {before === after ? (
          <span>no change</span>
        ) : (
          <>
            <span className="tabular-nums line-through decoration-muted-foreground/40">{before}</span>
            {change}
          </>
        )}
      </div>
    </Card>
  )
}

function Kpis({ baseline, scenario }: { baseline: ScenarioView; scenario: ScenarioView }) {
  const [b, s] = [baseline.dashboard, scenario.dashboard]
  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <Compare label="Cash today" before={formatMoney(b.cashToday)} after={formatMoney(s.cashToday)} change={<Change after={s.cashToday} before={b.cashToday} />} />
      <Compare
        label="13-week minimum cash"
        before={formatMoney(b.minimumForecastCash)}
        after={formatMoney(s.minimumForecastCash)}
        change={<Change after={s.minimumForecastCash} before={b.minimumForecastCash} />}
      />
      <Compare label="Runway" before={formatRunway(b.runwayMonths)} after={formatRunway(s.runwayMonths)} />
      <Compare
        label="Overdue receivables"
        before={formatMoney(b.overdueReceivables)}
        after={formatMoney(s.overdueReceivables)}
        change={<Change after={s.overdueReceivables} before={b.overdueReceivables} />}
      />
    </div>
  )
}

function Exposure({ baseline, scenario }: { baseline: ScenarioView; scenario: ScenarioView }) {
  return (
    <table className="w-full text-sm">
      <thead>
        <tr className="text-left text-xs text-muted-foreground">
          <th scope="col" className="pb-2 font-medium">Currency</th>
          <th scope="col" className="pb-2 text-right font-medium">Baseline</th>
          <th scope="col" className="pb-2 text-right font-medium">Scenario</th>
          <th scope="col" className="pb-2 text-right font-medium">Change</th>
        </tr>
      </thead>
      <tbody className="divide-y">
        {baseline.exposure.map((b) => {
          const s = scenario.exposure.find((r) => r.currency === b.currency) ?? b
          return (
            <tr key={b.currency}>
              <th scope="row" className="py-3 text-left font-normal">
                <span className="rounded-md bg-muted px-1.5 py-0.5 font-mono text-xs font-medium">{b.currency}</span>
                <span className="ml-2 text-xs text-muted-foreground tabular-nums">{formatMoney(b.net)}</span>
              </th>
              <td className="py-3 pl-4 text-right whitespace-nowrap tabular-nums">
                {formatMoney(b.netPln)}
                <div className="text-[11px] text-muted-foreground">at {b.midRate}</div>
              </td>
              <td className="py-3 pl-4 text-right whitespace-nowrap tabular-nums">
                {formatMoney(s.netPln)}
                <div className="text-[11px] text-muted-foreground">at {s.midRate}</div>
              </td>
              <td className="py-3 pl-4 text-right"><Change after={s.netPln} before={b.netPln} /></td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function worstText(rule: LimitRule) {
  const worst = rule.worst.at(0)
  if (!worst) {
    return '—'
  }
  const scope = rule.type === 'CustomerConcentration' ? ` · ${worst.scopeLabel}` : ''
  return `${formatLimitValue(worst.value, rule.unit)}${scope}`
}

function Limits({ baseline, scenario }: { baseline: ScenarioView; scenario: ScenarioView }) {
  return (
    <ul className="divide-y">
      {baseline.limits.map((b) => {
        const s = scenario.limits.find((r) => r.id === b.id) ?? b
        const changed = s.status !== b.status
        return (
          <li key={b.id} className={cn('space-y-2 py-3 first:pt-0 last:pb-0', changed && '-mx-3 rounded-lg bg-destructive/5 px-3 first:pt-3 last:pb-3')}>
            <div className="flex items-center justify-between gap-3">
              <span className="text-sm font-medium">{b.name}</span>
              {changed ? <strong className="text-xs font-semibold text-destructive">status changes</strong> : null}
            </div>
            <div className="flex flex-wrap items-center gap-2 text-xs tabular-nums">
              <LimitStatusBadge status={b.status} />
              <span className="text-muted-foreground">{worstText(b)}</span>
              <ArrowRight className="mx-1 size-3.5 text-muted-foreground" aria-hidden="true" />
              <LimitStatusBadge status={s.status} />
              <span>{worstText(s)}</span>
            </div>
          </li>
        )
      })}
    </ul>
  )
}

function shockLabel(currency: string, shock: number) {
  return `${currency} ${shock > 0 ? '+' : ''}${String(Math.round(shock * 10_000) / 100)}%`
}

/** What-if FX shock (SPEC F5, step 3.1): the same calculations with moved rates, next to the live numbers. */
export function ScenariosPage() {
  const [inputs, setInputs] = useState<ShockInputs>({ EUR: '-5', USD: '' })
  const run = useFxShock()
  const shocks = toShocks(inputs)
  const result = run.data

  const onSubmit = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault()
    run.mutate(shocks)
  }

  return (
    <div className="flex animate-in flex-col gap-6 duration-500 fade-in slide-in-from-bottom-1">
      <PageHeader
        title="Scenarios: FX shock"
        description="Rates move from today: open invoices, cash and the forecast are revalued. Revenue already booked keeps the rate of its day, so customer concentration barely moves. Nothing is saved."
      />

      <Card aria-label="Shock">
        <form onSubmit={onSubmit}>
          <CardHeader>
            <div className="space-y-1">
              <CardTitle>Move the rates</CardTitle>
              <CardDescription>Against PLN, from today's NBP mid rate; between −50% and +50%</CardDescription>
            </div>
            <div className="flex flex-wrap gap-2">
              {presets.map((p) => (
                <Button key={p.label} variant="outline" size="sm" className="rounded-full" onClick={() => { setInputs(p.inputs) }}>
                  {p.label}
                </Button>
              ))}
            </div>
          </CardHeader>
          <CardContent className="grid gap-6 md:grid-cols-[1fr_1fr_auto] md:items-end">
            {currencies.map((c) => (
              <div key={c} className="space-y-3">
                <div className="flex items-center justify-between gap-3">
                  <Label htmlFor={`shock-${c}`}>{c} move, %</Label>
                  <Input
                    id={`shock-${c}`}
                    inputMode="decimal"
                    value={inputs[c]}
                    placeholder="0"
                    className="h-8 w-20 text-right font-mono tabular-nums"
                    onChange={(e) => { setInputs({ ...inputs, [c]: e.target.value }) }}
                  />
                </div>
                <Slider
                  aria-label={`${c} move`}
                  min={-20}
                  max={20}
                  step={0.5}
                  value={[sliderValue(inputs[c])]}
                  onValueChange={([v = 0]) => { setInputs({ ...inputs, [c]: v === 0 ? '' : String(v) }) }}
                />
                <div className="flex justify-between font-mono text-[10px] text-muted-foreground"><span>−20%</span><span>0</span><span>+20%</span></div>
              </div>
            ))}
            <div className="flex gap-2">
              <Button variant="ghost" size="icon" aria-label="Reset" onClick={() => { setInputs({ EUR: '', USD: '' }) }}>
                <RotateCcw aria-hidden="true" />
              </Button>
              <Button type="submit" className="min-w-28" disabled={Object.keys(shocks).length === 0 || run.isPending}>
                {run.isPending ? <Calculator className="animate-pulse" aria-hidden="true" /> : <Play aria-hidden="true" />}
                {run.isPending ? 'Calculating…' : 'Run'}
              </Button>
            </div>
          </CardContent>
        </form>
      </Card>

      {run.isError ? (
        <ErrorNote>
          {run.error instanceof ApiError && run.error.status === 400
            ? 'Each move must be between −50% and +50%, in hundredths of a percent at most.'
            : 'The scenario could not be calculated; try again.'}
        </ErrorNote>
      ) : null}

      {run.isPending && !result ? <Skeleton className="h-40 rounded-xl" /> : null}

      {!result && !run.isPending ? (
        <div className="flex flex-col items-center gap-3 rounded-xl border border-dashed px-6 py-14 text-center">
          <span className="grid size-11 place-items-center rounded-full bg-primary/10 text-primary">
            <Calculator className="size-5" aria-hidden="true" />
          </span>
          <p className="text-sm font-medium">Pick a preset or move a slider, then run</p>
          <p className="max-w-md text-xs text-muted-foreground">
            You get the baseline and the scenario side by side: key figures, FX exposure, limit statuses and the 13-week forecast.
          </p>
        </div>
      ) : null}

      {result ? (
        <div className="flex animate-in flex-col gap-6 duration-500 fade-in">
          <section aria-label="Key figures" className="space-y-3">
            <h2 className="flex flex-wrap items-center gap-2 text-sm font-semibold">
              Key figures, PLN
              {Object.entries(result.shocks).map(([c, v]) => <Badge key={c} variant="secondary" className="font-mono">{shockLabel(c, v)}</Badge>)}
            </h2>
            <Kpis baseline={result.baseline} scenario={result.scenario} />
          </section>

          <div className="grid gap-4 xl:grid-cols-2">
            <Card aria-label="FX exposure">
              <CardHeader><CardTitle>FX exposure (PLN)</CardTitle></CardHeader>
              <CardContent><Exposure baseline={result.baseline} scenario={result.scenario} /></CardContent>
            </Card>
            <Card aria-label="Limits">
              <CardHeader><CardTitle>Limits</CardTitle></CardHeader>
              <CardContent><Limits baseline={result.baseline} scenario={result.scenario} /></CardContent>
            </Card>
          </div>

          <Card aria-label="13-week cash forecast">
            <CardHeader>
              <div className="space-y-1">
                <CardTitle>13-week cash forecast</CardTitle>
                <CardDescription>Weekly closing balance, baseline against the scenario</CardDescription>
              </div>
            </CardHeader>
            <CardContent className="pt-2">
              <Suspense fallback={<Skeleton className="h-72" />}>
                <ScenarioChart baseline={result.baseline.dashboard.forecast} scenario={result.scenario.dashboard.forecast} />
              </Suspense>
            </CardContent>
          </Card>
        </div>
      ) : null}
    </div>
  )
}
