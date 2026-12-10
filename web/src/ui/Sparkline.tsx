import { useId } from 'react'

/**
 * A tiny trend line drawn as plain SVG (no chart library on the first screen). The points are only used for the
 * shape; the numbers a person reads are formatted elsewhere from the API's strings.
 */
export function Sparkline({ points, highlightMin = false, className }: { points: number[]; highlightMin?: boolean; className?: string }) {
  const gradient = useId()
  if (points.length < 2) {
    return null
  }
  const [width, height, pad] = [120, 36, 3]
  const min = Math.min(...points)
  const max = Math.max(...points)
  const span = max - min || 1
  const x = (i: number) => (i / (points.length - 1)) * width
  const y = (v: number) => pad + (1 - (v - min) / span) * (height - pad * 2)
  const line = points.map((v, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)},${y(v).toFixed(1)}`).join(' ')
  const minIndex = points.indexOf(min)
  return (
    <svg viewBox={`0 0 ${String(width)} ${String(height)}`} preserveAspectRatio="none" className={className} aria-hidden="true">
      <defs>
        <linearGradient id={gradient} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="var(--chart-1)" stopOpacity="0.28" />
          <stop offset="1" stopColor="var(--chart-1)" stopOpacity="0" />
        </linearGradient>
      </defs>
      <path d={`${line} L${String(width)},${String(height)} L0,${String(height)} Z`} fill={`url(#${gradient})`} />
      <path d={line} fill="none" stroke="var(--chart-1)" strokeWidth="1.75" strokeLinejoin="round" strokeLinecap="round" vectorEffect="non-scaling-stroke" />
      {highlightMin ? <circle cx={x(minIndex)} cy={y(min)} r="2.5" fill="var(--warning)" vectorEffect="non-scaling-stroke" /> : null}
    </svg>
  )
}
