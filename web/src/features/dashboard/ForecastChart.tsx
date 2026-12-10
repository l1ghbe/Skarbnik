import { Bar, BarChart, CartesianGrid, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { ForecastWeek } from '../../api/types'
import { formatAmount, formatDate, formatMoney } from '../../ui/format'

/**
 * 13-week closing cash (SPEC F1). Plotting needs numbers, so amounts are converted for bar heights only;
 * every value a person reads (axis, tooltip) is formatted from the original string.
 */
export function ForecastChart({ weeks }: { weeks: ForecastWeek[] }) {
  const data = weeks.map((w) => ({ week: `W${String(w.week)}`, closing: Number(w.closing.amount), source: w }))
  return (
    <ResponsiveContainer width="100%" height={280}>
      <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 24 }}>
        <CartesianGrid strokeDasharray="3 3" vertical={false} />
        <XAxis dataKey="week" />
        <YAxis tickFormatter={(v: number) => formatAmount(`${(v / 1000).toFixed(0)}.00`).replace(/,00$/, ' k')} />
        <Tooltip
          formatter={(_value, _name, item) => {
            const week = (item.payload as { source: ForecastWeek }).source
            return [formatMoney(week.closing), `Closing cash ${formatDate(week.start)}–${formatDate(week.end)}`]
          }}
        />
        <ReferenceLine y={0} stroke="currentColor" />
        <Bar dataKey="closing" fill="var(--chart-1)" isAnimationActive={false} />
      </BarChart>
    </ResponsiveContainer>
  )
}
