using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Domain;

public enum AlertStatus
{
    Open,
    Acknowledged,
    Resolved,
}

/// <summary>Audit actions written for alert changes (SPEC F4: every state change is audited).</summary>
public static class AlertActions
{
    public const string Opened = "AlertOpened";
    public const string Escalated = "AlertEscalated";
    public const string Deescalated = "AlertDeescalated";
    public const string Acknowledged = "AlertAcknowledged";
    public const string Resolved = "AlertResolved";
}

/// <summary>What an alert looked like at one moment; serialised into the audit log as before/after.</summary>
public sealed record AlertState(
    AlertStatus Status, AlertSeverity Severity, long ObservedValue, Guid? AcknowledgedBy, string? AcknowledgementComment);

/// <summary>One state change of an alert, ready to be written to the audit log.</summary>
public sealed record AlertTransition(string Action, Alert Alert, AlertState? Before, AlertState After, Guid? ActorId);

/// <summary>
/// Alert state machine (SPEC F4, §5.1): Open → Acknowledged → Resolved.
/// - One active alert per (rule, scope): a repeated breach updates this alert instead of opening another.
/// - Warning → Breach while acknowledged re-opens it: the situation got worse and needs attention again.
/// - Resolved is final; a later breach opens a new alert.
/// - Acknowledging needs a comment and is only possible for an open alert.
/// </summary>
public sealed class Alert : ITenantScoped
{
    public const int MaxCommentLength = 1000;

    private Alert()
    {
        ScopeKey = string.Empty;
        ScopeLabel = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RuleId { get; private set; }

    /// <summary>Customer id for concentration, <see cref="LimitScopes.Company"/> for company-wide rules.</summary>
    public string ScopeKey { get; private set; }

    /// <summary>Human-readable scope (customer name) as of the last evaluation.</summary>
    public string ScopeLabel { get; private set; }

    public AlertSeverity Severity { get; private set; }

    public AlertStatus Status { get; private set; }

    /// <summary>Latest observed value, in the rule's unit.</summary>
    public long ObservedValue { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? AcknowledgedBy { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public string? AcknowledgementComment { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL <c>xmin</c>): evaluation and acknowledgement may race.</summary>
    public uint Version { get; private set; }

    public bool IsActive => Status != AlertStatus.Resolved;

    public AlertState State => new(Status, Severity, ObservedValue, AcknowledgedBy, AcknowledgementComment);

    public static AlertTransition Open(
        LimitRule rule, string scopeKey, string scopeLabel, AlertSeverity severity, long observed, DateTimeOffset now)
    {
        var alert = new Alert
        {
            Id = Guid.CreateVersion7(),
            TenantId = rule.TenantId,
            RuleId = rule.Id,
            ScopeKey = scopeKey,
            ScopeLabel = scopeLabel,
            Severity = severity,
            Status = AlertStatus.Open,
            ObservedValue = observed,
            OpenedAt = now,
            UpdatedAt = now,
        };
        return new AlertTransition(AlertActions.Opened, alert, null, alert.State, ActorId: null);
    }

    /// <summary>
    /// Applies a new evaluation. <paramref name="target"/> comes from <see cref="LimitEvaluator.Target"/>;
    /// null resolves the alert. Returns null when only the observed value moved (not an audited state change).
    /// </summary>
    public AlertTransition? Apply(AlertSeverity? target, long observed, string scopeLabel, DateTimeOffset now)
    {
        EnsureActive();
        var before = State;
        ObservedValue = observed;
        ScopeLabel = scopeLabel;

        string action;
        if (target is null)
        {
            Status = AlertStatus.Resolved;
            ResolvedAt = now;
            action = AlertActions.Resolved;
        }
        else if (target == Severity)
        {
            return null;
        }
        else if (target == AlertSeverity.Breach)
        {
            Severity = AlertSeverity.Breach;
            Status = AlertStatus.Open; // worse than what was acknowledged: needs attention again
            action = AlertActions.Escalated;
        }
        else
        {
            Severity = AlertSeverity.Warning;
            action = AlertActions.Deescalated;
        }

        UpdatedAt = now;
        return new AlertTransition(action, this, before, State, ActorId: null);
    }

    /// <summary>The scope or the rule is gone (customer without revenue, rule disabled): nothing to watch any more.</summary>
    public AlertTransition Resolve(DateTimeOffset now) => Apply(null, ObservedValue, ScopeLabel, now)!;

    public AlertTransition Acknowledge(Guid userId, string comment, DateTimeOffset now)
    {
        EnsureActive();
        if (Status != AlertStatus.Open)
        {
            throw new LimitRuleException("Only an open alert can be acknowledged.");
        }

        if (string.IsNullOrWhiteSpace(comment) || comment.Trim().Length > MaxCommentLength)
        {
            throw new LimitRuleException($"Acknowledging needs a comment of at most {MaxCommentLength} characters.");
        }

        var before = State;
        Status = AlertStatus.Acknowledged;
        AcknowledgedBy = userId;
        AcknowledgedAt = now;
        AcknowledgementComment = comment.Trim();
        UpdatedAt = now;
        return new AlertTransition(AlertActions.Acknowledged, this, before, State, userId);
    }

    private void EnsureActive()
    {
        if (!IsActive)
        {
            throw new LimitRuleException("A resolved alert cannot change; a new breach opens a new alert.");
        }
    }
}
