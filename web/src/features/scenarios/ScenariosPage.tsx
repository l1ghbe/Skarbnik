import { lazy, Suspense, useState, type ReactNode, type SubmitEvent } from 'react'
import { ApiError } from '../../api/client'
import { useFxShock } from '../../api/queries'
import type { LimitRule, Money, ScenarioView } from '../../api/types'
import { amountChange, formatChange, formatLimitValue, formatMoney, formatRunway } from '../../ui/format'
import { Loading } from '../../ui/Status'
import { currencies, presets, toShocks, type ShockInputs } from './shocks'

const ScenarioChart = lazy(() => import('./ScenarioChart').then((m) => ({ default: m.ScenarioChart })))

function ChangeCell({ after, before }: { after: Money; before: Money }) {
  const change = amountChange(after.amount, before.amount)
  const tone = change.startsWith('-') ? 'change--down' : change.startsWith('+') ? 'change--up' : ''
  return <td className={`num ${tone}`}>{change === '0.00' ? '—' : formatChange(change)}</td>
}

function Row({ label, before, after, change }: { label: string; before: ReactNode; after: ReactNode; change: ReactNode }) {
  return (
    <tr>
      <th scope="row">{label}</th>
      <td className="num">{before}</td>
      <td className="num">{after}</td>
      {change}
    </tr>
  )
}

function Head({ first }: { first: string }) {
  return (
    <thead>
      <tr>
        <th scope="col">{first}</th>
        <th scope="col" className="num">Baseline</th>
        <th scope="col" className="num">Scenario</th>
        <th scope="col" className="num">Change</th>
      </tr>
    </thead>
  )
}

function Kpis({ baseline, scenario }: { baseline: ScenarioView; scenario: ScenarioView }) {
  const [b, s] = [baseline.dashboard, scenario.dashboard]
  return (
    <table className="table">
      <Head first="Key figure (PLN)" />
      <tbody>
        <Row label="Cash today" before={formatMoney(b.cashToday)} after={formatMoney(s.cashToday)} change={<ChangeCell after={s.cashToday} before={b.cashToday} />} />
        <Row
          label="13-week minimum cash"
          before={formatMoney(b.minimumForecastCash)}
          after={formatMoney(s.minimumForecastCash)}
          change={<ChangeCell after={s.minimumForecastCash} before={b.minimumForecastCash} />}
        />
        <Row label="Runway" before={formatRunway(b.runwayMonths)} after={formatRunway(s.runwayMonths)} change={<td />} />
        <Row
          label="Overdue receivables"
          before={formatMoney(b.overdueReceivables)}
          after={formatMoney(s.overdueReceivables)}
          change={<ChangeCell after={s.overdueReceivables} before={b.overdueReceivables} />}
        />
      </tbody>
    </table>
  )
}

function Exposure({ baseline, scenario }: { baseline: ScenarioView; scenario: ScenarioView }) {
  return (
    <table className="table">
      <Head first="Net exposure" />
      <tbody>
        {baseline.exposure.map((b) => {
          const s = scenario.exposure.find((r) => r.currency === b.currency) ?? b
          return (
            <Row
              key={b.currency}
              label={`${b.currency} ${formatMoney(b.net)}`}
              before={<>{formatMoney(b.netPln)}<div className="note">at {b.midRate}</div></>}
              after={<>{formatMoney(s.netPln)}<div className="note">at {s.midRate}</div></>}
              change={<ChangeCell after={s.netPln} before={b.netPln} />}
            />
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
    <table className="table">
      <thead>
        <tr>
          <th scope="col">Rule</th>
          <th scope="col">Baseline</th>
          <th scope="col">Scenario</th>
        </tr>
      </thead>
      <tbody>
        {baseline.limits.map((b) => {
          const s = scenario.limits.find((r) => r.id === b.id) ?? b
          const changed = s.status !== b.status
          return (
            <tr key={b.id} className={changed ? 'row-changed' : undefined}>
              <th scope="row">{b.name}</th>
              <td><span className={`badge badge--${b.status.toLowerCase()}`}>{b.status}</span> {worstText(b)}</td>
              <td>
                <span className={`badge badge--${s.status.toLowerCase()}`}>{s.status}</span> {worstText(s)}
                {changed ? <strong className="note"> status changes</strong> : null}
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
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
    <div className="page">
      <header className="page__header">
        <h1>Scenarios: FX shock</h1>
        <p className="note">
          Rates move from today: open invoices, cash and the forecast are revalued. Revenue already booked keeps the
          rate of its day, so customer concentration barely moves. Nothing is saved.
        </p>
      </header>
      <form className="toolbar" onSubmit={onSubmit}>
        {currencies.map((c) => (
          <label key={c} className="search">
            {c} move, %
            <input
              inputMode="decimal"
              value={inputs[c]}
              placeholder="0"
              onChange={(e) => { setInputs({ ...inputs, [c]: e.target.value }) }}
            />
          </label>
        ))}
        <div className="presets">
          {presets.map((p) => (
            <button key={p.label} type="button" className="button" onClick={() => { setInputs(p.inputs) }}>
              {p.label}
            </button>
          ))}
        </div>
        <button type="submit" className="button button--primary" disabled={Object.keys(shocks).length === 0 || run.isPending}>
          {run.isPending ? 'Calculating…' : 'Run'}
        </button>
      </form>
      {run.isError ? (
        <p className="status status--error" role="alert">
          {run.error instanceof ApiError && run.error.status === 400
            ? 'Each move must be between −50% and +50%, in hundredths of a percent at most.'
            : 'The scenario could not be calculated; try again.'}
        </p>
      ) : null}
      {result ? (
        <>
          <section className="panel" aria-label="Key figures">
            <h2>
              Key figures —{' '}
              {Object.entries(result.shocks).map(([c, v]) => `${c} ${v > 0 ? '+' : ''}${String(Math.round(v * 10_000) / 100)}%`).join(', ')}
            </h2>
            <Kpis baseline={result.baseline} scenario={result.scenario} />
          </section>
          <section className="panel" aria-label="FX exposure">
            <h2>FX exposure (PLN)</h2>
            <Exposure baseline={result.baseline} scenario={result.scenario} />
          </section>
          <section className="panel" aria-label="Limits">
            <h2>Limits</h2>
            <Limits baseline={result.baseline} scenario={result.scenario} />
          </section>
          <section className="panel" aria-label="13-week cash forecast">
            <h2>13-week cash forecast</h2>
            <Suspense fallback={<Loading what="the chart" />}>
              <ScenarioChart baseline={result.baseline.dashboard.forecast} scenario={result.scenario.dashboard.forecast} />
            </Suspense>
          </section>
        </>
      ) : null}
    </div>
  )
}
