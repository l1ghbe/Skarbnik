import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../api/client'
import { useAcknowledgeAlert, useAlerts, useLimits } from '../../api/queries'
import type { Alert, LimitRule, LimitStatus } from '../../api/types'
import { formatDateTime, formatLimitValue } from '../../ui/format'
import { LoadError, Loading } from '../../ui/Status'
import { WriteButton } from '../../ui/WriteButton'

/** Same limit as the API (Alert.MaxCommentLength). */
const MaxCommentLength = 1000

function StatusBadge({ status }: { status: LimitStatus | Alert['severity'] }) {
  return <span className={`badge badge--${status.toLowerCase()}`}>{status === 'Ok' ? 'OK' : status}</span>
}

function thresholdWord(rule: Pick<LimitRule, 'direction'>) {
  return rule.direction === 'AboveIsWorse' ? 'above' : 'below'
}

function RulesTable({ rules }: { rules: LimitRule[] }) {
  return (
    <table className="table">
      <thead>
        <tr>
          <th scope="col">Rule</th>
          <th scope="col">Status</th>
          <th scope="col">Worst now</th>
          <th scope="col">Warning</th>
          <th scope="col">Breach</th>
        </tr>
      </thead>
      <tbody>
        {rules.map((rule) => {
          const worst = rule.worst.at(0)
          return (
            <tr key={rule.id}>
              <th scope="row">
                {rule.name}
                {rule.enabled ? null : <span className="note"> (disabled)</span>}
                <div className="note">
                  {rule.type === 'CustomerConcentration' ? `${String(rule.scopeCount)} customers measured` : 'Company-wide'}
                </div>
              </th>
              <td><StatusBadge status={rule.status} /></td>
              <td>
                {worst ? (
                  <>
                    {formatLimitValue(worst.value, rule.unit)}
                    {rule.type === 'CustomerConcentration' ? <div className="note">{worst.scopeLabel}</div> : null}
                  </>
                ) : '—'}
              </td>
              <td>{thresholdWord(rule)} {formatLimitValue(rule.warningThreshold, rule.unit)}</td>
              <td>{thresholdWord(rule)} {formatLimitValue(rule.breachThreshold, rule.unit)}</td>
            </tr>
          )
        })}
      </tbody>
    </table>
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

  if (!open) {
    return <WriteButton onClick={() => { setOpen(true) }}>Acknowledge</WriteButton>
  }

  const onSubmit = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault()
    acknowledge.mutate({ id: alert.id, comment: comment.trim() })
  }

  return (
    <form className="ack" onSubmit={onSubmit}>
      <label>
        Comment (required)
        <textarea
          value={comment}
          maxLength={MaxCommentLength}
          rows={2}
          required
          onChange={(e) => { setComment(e.target.value) }}
          placeholder="What is being done about it?"
        />
      </label>
      <div className="ack__actions">
        <WriteButton type="submit" className="button button--primary" disabled={comment.trim() === '' || acknowledge.isPending}>
          {acknowledge.isPending ? 'Saving…' : 'Acknowledge'}
        </WriteButton>
        <button type="button" className="link" onClick={() => { setOpen(false) }}>Cancel</button>
      </div>
      {acknowledge.isError ? <p className="status status--error" role="alert">{acknowledgeError(acknowledge.error)}</p> : null}
    </form>
  )
}

function AlertCard({ alert }: { alert: Alert }) {
  return (
    <li className={`alert alert--${alert.severity.toLowerCase()}`}>
      <div className="alert__head">
        <StatusBadge status={alert.severity} />
        <strong>{alert.ruleName}</strong>
        {alert.scopeKey === 'company' ? null : <span>— {alert.scopeLabel}</span>}
        <span className="badge">{alert.status}</span>
      </div>
      <p className="alert__numbers">
        Now {formatLimitValue(alert.observedValue, alert.unit)} · warning {formatLimitValue(alert.warningThreshold, alert.unit)} ·
        breach {formatLimitValue(alert.breachThreshold, alert.unit)}
      </p>
      <p className="note">
        Opened {formatDateTime(alert.openedAt)}
        {alert.status === 'Resolved' ? ` · resolved ${formatDateTime(alert.resolvedAt)}` : ` · last change ${formatDateTime(alert.updatedAt)}`}
      </p>
      {alert.acknowledgementComment ? (
        <p className="alert__comment">
          Acknowledged {formatDateTime(alert.acknowledgedAt)}: “{alert.acknowledgementComment}”
        </p>
      ) : null}
      {alert.status === 'Open' ? <AcknowledgeForm alert={alert} /> : null}
    </li>
  )
}

/** Limits & alerts (SPEC F4, step 2.5). Alerts arrive live; acknowledging is audited on the server. */
export function LimitsPage() {
  const limits = useLimits()
  const active = useAlerts()
  const resolved = useAlerts('Resolved', 20)

  return (
    <div className="page">
      <header className="page__header">
        <h1>Limits &amp; alerts</h1>
      </header>

      <section className="panel" aria-label="Limit rules">
        <h2>Rules</h2>
        {limits.isPending ? <Loading what="limit rules" /> : null}
        {limits.isError ? <LoadError what="limit rules" error={limits.error} /> : null}
        {limits.data ? <RulesTable rules={limits.data.rules} /> : null}
      </section>

      <section className="panel" aria-label="Active alerts">
        <h2>Active alerts</h2>
        {active.isPending ? <Loading what="alerts" /> : null}
        {active.isError ? <LoadError what="alerts" error={active.error} /> : null}
        {active.data?.items.length === 0 ? <p className="note">No active alerts — every limit is within bounds.</p> : null}
        <ul className="alerts">
          {active.data?.items.map((a) => <AlertCard key={a.id} alert={a} />)}
        </ul>
      </section>

      <section className="panel" aria-label="Recently resolved alerts">
        <h2>Recently resolved</h2>
        {resolved.data?.items.length === 0 ? <p className="note">Nothing resolved yet.</p> : null}
        <ul className="alerts">
          {resolved.data?.items.map((a) => <AlertCard key={a.id} alert={a} />)}
        </ul>
      </section>
    </div>
  )
}

