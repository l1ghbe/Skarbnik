using Skarbnik.Core.Limits.Domain;

namespace Skarbnik.Core.Limits.Application;

/// <summary>An alert as clients see it (live pushes now, the Limits &amp; Alerts screen in step 2.5).</summary>
public sealed record AlertDto(
    Guid Id,
    Guid RuleId,
    LimitRuleType RuleType,
    string RuleName,
    LimitUnit Unit,
    string ScopeKey,
    string ScopeLabel,
    AlertSeverity Severity,
    AlertStatus Status,
    long ObservedValue,
    long WarningThreshold,
    long BreachThreshold,
    DateTimeOffset OpenedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? AcknowledgedAt,
    string? AcknowledgementComment,
    DateTimeOffset? ResolvedAt)
{
    public static AlertDto From(Alert a, LimitRule rule) => new(
        a.Id, a.RuleId, rule.Type, rule.Name, rule.Unit, a.ScopeKey, a.ScopeLabel, a.Severity, a.Status, a.ObservedValue,
        rule.WarningThreshold, rule.BreachThreshold, a.OpenedAt, a.UpdatedAt, a.AcknowledgedAt, a.AcknowledgementComment,
        a.ResolvedAt);
}

/// <summary>Published after an evaluation committed alert state changes (SPEC §7.3 <c>alertChanged</c>).</summary>
public sealed record AlertsChanged(Guid TenantId, IReadOnlyList<AlertDto> Alerts);
