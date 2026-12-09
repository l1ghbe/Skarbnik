import type { ReactNode } from 'react'

interface TileProps {
  label: string
  value: ReactNode
  hint?: ReactNode
  tone?: 'neutral' | 'warning'
}

/** A KPI tile: label, big right-aligned number, optional hint. */
export function Tile({ label, value, hint, tone = 'neutral' }: TileProps) {
  return (
    <section className={`tile tile--${tone}`} aria-label={label}>
      <h2 className="tile__label">{label}</h2>
      <p className="tile__value">{value}</p>
      {hint ? <p className="tile__hint">{hint}</p> : null}
    </section>
  )
}
