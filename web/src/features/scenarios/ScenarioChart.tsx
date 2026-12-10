import { Bar, BarChart, CartesianGrid, Legend, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { ForecastWeek } from '../../api/types'
import { formatAmount, formatMoney } from '../../ui/format'

/**
 * 13-week closing cash, baseline next to the scenario. Bar heights need numbers; every value a person reads is
 * formatted from the API's strings.
 */
export function ScenarioChart({ baseline, scenario }: { baseline: ForecastWeek[]; scenario: ForecastWeek[] }) {
  const data = baseline.map((w, i) => ({
    week: `W${String(w.week)}`,
    baseline: Number(w.closing.amount),
    scenario: Number(scenario[i]?.closing.amount ?? 0),
    source: { baseline: w, scenario: scenario[i] },
  }))
  return (
    <ResponsiveContainer width="100%" height={280}>
      <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 24 }}>
        <CartesianGrid strokeDasharray="3 3" vertical={false} />
        <XAxis dataKey="week" />
        <YAxis tickFormatter={(v: number) => formatAmount(`${(v / 1000).toFixed(0)}.00`).replace(/,00$/, ' k')} />
        <Tooltip
          formatter={(_value, name, item) => {
            const weeks = (item.payload as { source: Record<string, ForecastWeek | undefined> }).source
            const week = weeks[String(name)]
            return [week ? formatMoney(week.closing) : '', name === 'baseline' ? 'Baseline' : 'Scenario']
          }}
        />
        <Legend formatter={(value) => (value === 'baseline' ? 'Baseline' : 'Scenario')} />
        <ReferenceLine y={0} stroke="currentColor" />
        <Bar dataKey="baseline" fill="var(--muted-foreground)" isAnimationActive={false} />
        <Bar dataKey="scenario" fill="var(--chart-1)" isAnimationActive={false} />
      </BarChart>
    </ResponsiveContainer>
  )
}
