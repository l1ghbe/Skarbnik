import { Area, AreaChart, CartesianGrid, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis, type TooltipContentProps } from 'recharts'
import type { ForecastWeek } from '../../api/types'
import { formatDate, formatMoney } from '../../ui/format'
import { compactPln } from '../../ui/chartFormat'

interface Point {
  week: string
  closing: number
  source: ForecastWeek
}

function WeekTooltip({ active, payload }: TooltipContentProps) {
  const point = active ? (payload.at(0)?.payload as Point | undefined) : undefined
  if (!point) {
    return null
  }
  const w = point.source
  const lines: [string, string][] = [
    ['Opening', formatMoney(w.opening)],
    ['Receipts', formatMoney(w.receipts)],
    ['Payables', formatMoney(w.payables)],
    ['Recurring', formatMoney(w.recurringOutflows)],
  ]
  return (
    <div className="min-w-56 rounded-lg border bg-popover px-3 py-2.5 text-xs text-popover-foreground shadow-lg">
      <p className="mb-2 font-medium">
        Week {w.week} · {formatDate(w.start)}–{formatDate(w.end)}
      </p>
      <dl className="space-y-1">
        {lines.map(([label, value]) => (
          <div key={label} className="flex justify-between gap-4">
            <dt className="text-muted-foreground">{label}</dt>
            <dd className="font-mono tabular-nums">{value}</dd>
          </div>
        ))}
        <div className="mt-1.5 flex justify-between gap-4 border-t pt-1.5 font-medium">
          <dt>Closing</dt>
          <dd className="font-mono tabular-nums">{formatMoney(w.closing)}</dd>
        </div>
      </dl>
    </div>
  )
}

/**
 * 13-week closing cash (SPEC F1) as an area, with the minimum-cash breach line. Plotting needs numbers, so amounts
 * are converted for the shape only; every value a person reads (axis, tooltip) is formatted from the API's strings.
 */
export function ForecastChart({ weeks, breachPln }: { weeks: ForecastWeek[]; breachPln: number | null }) {
  const data: Point[] = weeks.map((w) => ({ week: `W${String(w.week)}`, closing: Number(w.closing.amount), source: w }))
  return (
    <ResponsiveContainer width="100%" height={300}>
      <AreaChart data={data} margin={{ top: 12, right: 12, bottom: 0, left: 4 }}>
        <defs>
          <linearGradient id="forecast-fill" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stopColor="var(--chart-1)" stopOpacity={0.3} />
            <stop offset="1" stopColor="var(--chart-1)" stopOpacity={0} />
          </linearGradient>
        </defs>
        <CartesianGrid stroke="var(--border)" vertical={false} />
        <XAxis dataKey="week" tickLine={false} axisLine={false} tick={{ fill: 'var(--muted-foreground)', fontSize: 12 }} />
        <YAxis
          width={64}
          tickLine={false}
          axisLine={false}
          tick={{ fill: 'var(--muted-foreground)', fontSize: 12 }}
          tickFormatter={compactPln}
          domain={[(min: number) => Math.min(min, breachPln ?? min) * 0.95, 'auto']}
        />
        <Tooltip content={WeekTooltip} cursor={{ stroke: 'var(--muted-foreground)', strokeDasharray: '4 4' }} />
        {breachPln === null ? null : (
          <ReferenceLine
            y={breachPln}
            stroke="var(--destructive)"
            strokeDasharray="6 4"
            label={{ value: `Breach ${compactPln(breachPln)}`, position: 'insideBottomRight', fill: 'var(--destructive)', fontSize: 11 }}
          />
        )}
        <Area
          type="monotone"
          dataKey="closing"
          stroke="var(--chart-1)"
          strokeWidth={2}
          fill="url(#forecast-fill)"
          activeDot={{ r: 4, strokeWidth: 2, stroke: 'var(--card)' }}
          isAnimationActive={false}
        />
      </AreaChart>
    </ResponsiveContainer>
  )
}
