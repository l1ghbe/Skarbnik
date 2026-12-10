using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Skarbnik.Core.Audit;
using Skarbnik.Core.Diagnostics;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Application;

public sealed record EvaluationSummary(int Rules, int Observations, int Transitions, int ActiveAlerts);

/// <summary>
/// One evaluation for the current tenant: measure, compare every enabled rule, move alerts through their state
/// machine and write an audit event per transition — all in one transaction (SPEC F4, §7.3 step 2).
/// </summary>
public sealed partial class LimitEngine(
    CoreDbContext db,
    ILimitMetricSource metrics,
    ITenantContext tenant,
    IEventPublisher events,
    TimeProvider time,
    ILogger<LimitEngine> logger)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<EvaluationSummary> EvaluateAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var correlationId = Tracing.CorrelationId(); // the trace of this run (LimitsWorker) or of the request
        var rules = await db.LimitRules.ToListAsync(ct);
        var active = await db.Alerts.Where(a => a.Status != AlertStatus.Resolved).ToListAsync(ct);
        var measured = await metrics.MeasureAsync(ct);

        var transitions = new List<AlertTransition>();
        var observations = 0;
        foreach (var rule in rules.Where(r => r.Enabled))
        {
            var current = active.Where(a => a.RuleId == rule.Id).ToDictionary(a => a.ScopeKey, StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var observation in measured.GetValueOrDefault(rule.Type) ?? [])
            {
                observations++;
                seen.Add(observation.ScopeKey);
                current.TryGetValue(observation.ScopeKey, out var alert);
                var target = LimitEvaluator.Target(rule, observation.Value, alert?.Severity);
                if (alert is null)
                {
                    if (target is { } severity)
                    {
                        var opened = Alert.Open(rule, observation.ScopeKey, observation.ScopeLabel, severity, observation.Value, now);
                        db.Alerts.Add(opened.Alert);
                        transitions.Add(opened);
                    }
                }
                else if (alert.Apply(target, observation.Value, observation.ScopeLabel, now) is { } changed)
                {
                    transitions.Add(changed);
                }
            }

            // Scopes no longer measured (a customer without revenue in the window) have nothing to alert about.
            transitions.AddRange(current.Values.Where(a => !seen.Contains(a.ScopeKey)).Select(a => a.Resolve(now)));
        }

        // Alerts of disabled or deleted rules.
        var enabled = rules.Where(r => r.Enabled).Select(r => r.Id).ToHashSet();
        transitions.AddRange(active.Where(a => a.IsActive && !enabled.Contains(a.RuleId)).Select(a => a.Resolve(now)));

        foreach (var t in transitions)
        {
            db.AuditEvents.Add(ToAudit(t, tenant.TenantId, now, correlationId));
        }

        await db.SaveChangesAsync(ct);
        if (transitions.Count > 0)
        {
            var byId = rules.ToDictionary(r => r.Id);
            await events.PublishAsync(
                new AlertsChanged(tenant.TenantId, [.. transitions.Select(t => AlertDto.From(t.Alert, byId[t.Alert.RuleId]))]), ct);
        }

        var summary = new EvaluationSummary(
            rules.Count(r => r.Enabled), observations, transitions.Count,
            active.Count(a => a.IsActive) + transitions.Count(t => t.Action == AlertActions.Opened));
        LogEvaluated(summary.Rules, summary.Observations, summary.Transitions, summary.ActiveAlerts, correlationId);
        return summary;
    }

    public static AuditEvent ToAudit(AlertTransition t, Guid tenantId, DateTimeOffset now, string correlationId) =>
        AuditEvent.Create(
            tenantId, t.ActorId, t.Action, nameof(Alert), t.Alert.Id.ToString(),
            t.Before is null ? null : JsonSerializer.Serialize(t.Before, Json),
            JsonSerializer.Serialize(t.After, Json),
            now, correlationId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Limits evaluated: {Rules} rule(s), {Observations} observation(s), {Transitions} alert change(s), {Active} active alert(s) [{CorrelationId}]")]
    private partial void LogEvaluated(int rules, int observations, int transitions, int active, string correlationId);
}
