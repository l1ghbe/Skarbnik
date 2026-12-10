/** Axis labels for charts: 1 250 000 → "1.25M", 480 000 → "480k" (labels only; values a person reads use format.ts). */
export function compactPln(value: number): string {
  const abs = Math.abs(value)
  if (abs >= 1_000_000) {
    return `${(value / 1_000_000).toFixed(abs >= 10_000_000 ? 1 : 2).replace(/\.?0+$/, '')}M`
  }
  if (abs >= 1_000) {
    return `${(value / 1_000).toFixed(0)}k`
  }
  return value.toFixed(0)
}
