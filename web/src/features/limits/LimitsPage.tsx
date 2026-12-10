import { Building2, CheckCheck, History, MessageSquareQuote, ShieldAlert, Users } from 'lucide-react'
import { useState, type SubmitEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import { Label, Textarea } from '@/components/ui/input'
import { cn } from '@/lib/utils'
import { ApiError } from '../../api/client'
import { useAcknowledgeAlert, useAlerts, useLimits } from '../../api/queries'
import type { Alert, LimitRule } from '../../api/types'
import { formatDateTime, formatLimitValue } from '../../ui/format'
import { LimitStatusBadge } from '../../ui/LimitStatusBadge'
import { PageHeader } from '../../ui/PageHeader'
import { ErrorNote, LoadError, Loading } from '../../ui/Status'
import { WriteButton } from '../../ui/WriteButton'
import { LimitGauge } from './LimitGauge'

/** Same limit as the API (Alert.MaxCommentLength). */
const MaxCommentLength = 1000

function thresholdWord(rule: Pick<LimitRule, 'direction'>) {
  return rule.direction === 'AboveIsWorse' ? 'above' : 'below'
}

function RuleCard({ rule }: { rule: LimitRule }) {
  const worst = rule.worst.at(0)
  const perCustomer = rule.type === 'CustomerConcentration'
  const Icon = perCustomer ? Users : Building2
  return (
    <Card aria-label={rule.name} className={cn('flex flex-col p-5', rule.enabled ? null : 'opacity-60')}>
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 items-start gap-3">
          <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-primary/10 text-primary">
            <Icon className="size-4" aria-hidden="true" />
          </span>
          <div className="min-w-0">
            <h3 className="text-sm font-semibold">
              {rule.name}
              {rule.enabled ? null : <span className="font-normal text-muted-foreground"> (disabled)</span>}
            </h3>
            <p className="text-xs text-muted-foreground">{perCustomer ? `${String(rule.scopeCount)} customers measured` : 'Company-wide'}</p>
          </div>
        </div>
        <LimitStatusBadge status={rule.status} />
      </div>

      <div className="mt-5 flex items-baseline justify-between gap-3">
        <span className="text-xs text-muted-foreground">{perCustomer && worst ? `Worst now · ${worst.scopeLabel}` : 'Now'}</span>
        <span className="text-xl font-semibold tracking-tight tabular-nums">{worst ? formatLimitValue(worst.value, rule.unit) : '—'}</span>
      </div>
      {worst ? (
        <div className="mt-2.5">
          <LimitGauge
            label={`${rule.name}: current value against thresholds`}
            value={worst.value}
            warning={rule.warningThreshold}
            breach={rule.breachThreshold}
            status={rule.status}
          />
        </div>
      ) : null}
      <dl className="mt-4 grid grid-cols-2 gap-3 border-t pt-3 text-xs">
        <div>
          <dt className="flex items-center gap-1.5 text-muted-foreground"><span className="size-2 rounded-full bg-warning" aria-hidden="true" />Warning</dt>
          <dd className="mt-0.5 font-medium whitespace-nowrap tabular-nums">{thresholdWord(rule)} {formatLimitValue(rule.warningThreshold, rule.unit)}</dd>
        </div>
        <div>
          <dt className="flex items-center gap-1.5 text-muted-foreground"><span className="size-2 rounded-full bg-destructive" aria-hidden="true" />Breach</dt>
          <dd className="mt-0.5 font-medium whitespace-nowrap tabular-nums">{thresholdWord(rule)} {formatLimitValue(rule.breachThreshold, rule.unit)}</dd>
        </div>
      </dl>
    </Card>
  )
}

function acknowledgeError(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 409) return 'The alert changed meanwhile (acknowledged or resolved). The list has been refreshed.'
    if (error.status === 403) return 'Your role cannot acknowledge alerts.'
    if (error.status === 400) return 'A comment of 1–1000 characters is required.'
    return `The server refused (HTTP ${String(error.status)}).`
  }
  return 'Network error; try again.'
}

/** Acknowledging needs a comment (SPEC F4); read-only roles see the button disabled with the reason. */
export function AcknowledgeForm({ alert }: { alert: Alert }) {
  const [open, setOpen] = useState(false)
  const [comment, setComment] = useState('')
  const acknowledge = useAcknowledgeAlert()

  const onSubmit = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault()
    acknowledge.mutate({ id: alert.id, comment: comment.trim() }, { onSuccess: () => { setOpen(false) } })
  }

  return (
    <>
      <WriteButton size="sm" variant="outline" onClick={() => { setOpen(true) }}>
        <CheckCheck aria-hidden="true" />
        Acknowledge
      </WriteButton>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="p-6">
          <form className="space-y-4" onSubmit={onSubmit}>
            <div className="space-y-1">
              <DialogTitle className="text-base font-semibold">Acknowledge alert</DialogTitle>
              <DialogDescription className="text-sm text-muted-foreground">
                {alert.ruleName}
                {alert.scopeKey === 'company' ? '' : ` — ${alert.scopeLabel}`}. The comment goes to the audit log with your name.
              </DialogDescription>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor={`ack-${alert.id}`}>Comment (required)</Label>
              <Textarea
                id={`ack-${alert.id}`}
                value={comment}
                maxLength={MaxCommentLength}
                rows={3}
                required
                onChange={(e) => { setComment(e.target.value) }}
                placeholder="What is being done about it?"
              />
              <p className="text-right text-[11px] text-muted-foreground tabular-nums">{comment.length} / {MaxCommentLength}</p>
            </div>
            {acknowledge.isError ? <ErrorNote>{acknowledgeError(acknowledge.error)}</ErrorNote> : null}
            <div className="flex justify-end gap-2">
              <Button variant="ghost" onClick={() => { setOpen(false) }}>Cancel</Button>
              <WriteButton type="submit" disabled={comment.trim() === '' || acknowledge.isPending}>
                {acknowledge.isPending ? 'Saving…' : 'Acknowledge'}
              </WriteButton>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </>
  )
}

function AlertCard({ alert }: { alert: Alert }) {
  const breach = alert.severity === 'Breach'
  return (
    <li
      className={cn(
        'relative overflow-hidden rounded-xl border bg-card p-4 pl-5 shadow-xs',
        'before:absolute before:inset-y-0 before:left-0 before:w-1',
        alert.status === 'Resolved' ? 'before:bg-muted-foreground/40' : breach ? 'before:bg-destructive' : 'before:bg-warning',
      )}
    >
      <div className="flex flex-wrap items-center gap-2">
        <LimitStatusBadge status={alert.severity} />
        <strong className="text-sm font-semibold">{alert.ruleName}</strong>
        {alert.scopeKey === 'company' ? null : <span className="text-sm text-muted-foreground">— {alert.scopeLabel}</span>}
        <Badge variant="outline" className="ml-auto">{alert.status}</Badge>
      </div>
      <p className="mt-2 text-[13px] tabular-nums">
        Now {formatLimitValue(alert.observedValue, alert.unit)} · warning {formatLimitValue(alert.warningThreshold, alert.unit)} ·
        breach {formatLimitValue(alert.breachThreshold, alert.unit)}
      </p>
      <p className="mt-1 text-xs text-muted-foreground">
        Opened {formatDateTime(alert.openedAt)}
        {alert.status === 'Resolved' ? ` · resolved ${formatDateTime(alert.resolvedAt)}` : ` · last change ${formatDateTime(alert.updatedAt)}`}
      </p>
      {alert.acknowledgementComment ? (
        <p className="mt-3 flex items-start gap-2 rounded-lg bg-muted/60 px-3 py-2 text-[13px]">
          <MessageSquareQuote className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
          <span>Acknowledged {formatDateTime(alert.acknowledgedAt)}: “{alert.acknowledgementComment}”</span>
        </p>
      ) : null}
      {alert.status === 'Open' ? <div className="mt-3"><AcknowledgeForm alert={alert} /></div> : null}
    </li>
  )
}

/** Limits & alerts (SPEC F4, step 2.5). Alerts arrive live; acknowledging is audited on the server. */
export function LimitsPage() {
  const limits = useLimits()
  const active = useAlerts()
  const resolved = useAlerts('Resolved', 20)

  return (
    <div className="flex animate-in flex-col gap-6 duration-500 fade-in slide-in-from-bottom-1">
      <PageHeader title="Limits & alerts" description="Each rule is measured on the live data. Crossing a threshold opens an alert; it closes by itself when the value is back within bounds." />

      <section aria-label="Limit rules" className="space-y-3">
        <h2 className="text-sm font-semibold">Rules</h2>
        {limits.isPending ? <Loading what="limit rules" /> : null}
        {limits.isError ? <LoadError what="limit rules" error={limits.error} /> : null}
        <div className="grid gap-4 [grid-template-columns:repeat(auto-fit,minmax(min(100%,20rem),1fr))]">
          {limits.data?.rules.map((rule) => <RuleCard key={rule.id} rule={rule} />)}
        </div>
      </section>

      <div className="grid gap-4 xl:grid-cols-2">
        <Card aria-label="Active alerts">
          <CardHeader>
            <div className="space-y-1">
              <CardTitle className="flex items-center gap-2"><ShieldAlert className="size-4 text-destructive" aria-hidden="true" />Active alerts</CardTitle>
              <CardDescription>Open and acknowledged; updated live</CardDescription>
            </div>
          </CardHeader>
          <CardContent>
            {active.isPending ? <Loading what="alerts" /> : null}
            {active.isError ? <LoadError what="alerts" error={active.error} /> : null}
            {active.data?.items.length === 0 ? <p className="text-sm text-muted-foreground">No active alerts — every limit is within bounds.</p> : null}
            <ul className="space-y-3">
              {active.data?.items.map((a) => <AlertCard key={a.id} alert={a} />)}
            </ul>
          </CardContent>
        </Card>
        <Card aria-label="Recently resolved alerts">
          <CardHeader>
            <div className="space-y-1">
              <CardTitle className="flex items-center gap-2"><History className="size-4 text-muted-foreground" aria-hidden="true" />Recently resolved</CardTitle>
              <CardDescription>The last 20 alerts that closed by themselves</CardDescription>
            </div>
          </CardHeader>
          <CardContent>
            {resolved.data?.items.length === 0 ? <p className="text-sm text-muted-foreground">Nothing resolved yet.</p> : null}
            <ul className="space-y-3">
              {resolved.data?.items.map((a) => <AlertCard key={a.id} alert={a} />)}
            </ul>
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
