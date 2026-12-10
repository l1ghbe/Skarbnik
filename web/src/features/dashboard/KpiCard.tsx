import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { Card } from '@/components/ui/card'
import { cn } from '@/lib/utils'

interface KpiCardProps {
  label: string
  value: string
  icon: LucideIcon
  hint?: ReactNode
  tone?: 'neutral' | 'warning' | 'danger'
  /** A small chart or note under the number. */
  children?: ReactNode
}

const toneText = { neutral: '', warning: 'text-warning', danger: 'text-destructive' } as const

/** A key figure: what it is, the number (as the API sent it, only formatted) and a hint or trend under it. */
export function KpiCard({ label, value, icon: Icon, hint, tone = 'neutral', children }: KpiCardProps) {
  return (
    <Card aria-label={label} className="group relative overflow-hidden p-5 transition-shadow hover:shadow-md">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-[13px] font-medium text-muted-foreground">{label}</h2>
        <span className="grid size-8 place-items-center rounded-lg bg-primary/10 text-primary">
          <Icon className="size-4" aria-hidden="true" />
        </span>
      </div>
      <p className={cn('mt-3 text-2xl leading-none 2xl:text-[26px] font-semibold tracking-tight tabular-nums', toneText[tone])}>{value}</p>
      {hint ? <p className="mt-2 text-xs text-muted-foreground">{hint}</p> : null}
      {children ? <div className="mt-3">{children}</div> : null}
    </Card>
  )
}
