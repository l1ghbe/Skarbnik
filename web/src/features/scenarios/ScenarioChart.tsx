import { Bar, BarChart, CartesianGrid, Legend, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { ForecastWeek } from '../../api/types'
import { compactPln } from '../../ui/chartFormat'
import { formatMoney } from '../../ui/format'

const axisTick = { fill: 'var(--muted-foreground)', fontSize: 12 }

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
    <ResponsiveContainer width="100%" height={300}>
      <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 4 }} barGap={2}>
        <CartesianGrid stroke="var(--border)" vertical={false} />
        <XAxis dataKey="week" tickLine={false} axisLine={false} tick={axisTick} />
        <YAxis width={64} tickLine={false} axisLine={false} tick={axisTick} tickFormatter={compactPln} />
        <Tooltip
          cursor={{ fill: 'var(--accent)', opacity: 0.6 }}
          contentStyle={{ background: 'var(--popover)', border: '1px solid var(--border)', borderRadius: 8, fontSize: 12 }}
          labelStyle={{ color: 'var(--foreground)', fontWeight: 500 }}
          formatter={(_value, name, item) => {
            const weeks = (item.payload as { source: Record<string, ForecastWeek | undefined> }).source
            const week = weeks[String(name)]
            return [week ? formatMoney(week.closing) : '', name === 'baseline' ? 'Baseline' : 'Scenario']
          }}
        />
        <Legend
          iconType="circle"
          iconSize={8}
          wrapperStyle={{ fontSize: 12, color: 'var(--muted-foreground)' }}
          formatter={(value) => (value === 'baseline' ? 'Baseline' : 'Scenario')}
        />
        <ReferenceLine y={0} stroke="var(--border)" />
        <Bar dataKey="baseline" fill="var(--muted-foreground)" fillOpacity={0.35} radius={[4, 4, 0, 0]} isAnimationActive={false} />
        <Bar dataKey="scenario" fill="var(--chart-1)" radius={[4, 4, 0, 0]} isAnimationActive={false} />
      </BarChart>
    </ResponsiveContainer>
  )
}
