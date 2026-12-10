using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;

namespace Skarbnik.Core.Limits.Api;

/// <summary>
/// Compares measurements with the tenant's rules without touching alerts: what <c>GET /limits</c> shows now and
/// what a what-if scenario shows for its own numbers (SPEC F4, F5). One code path, so both read the same.
/// </summary>
public sealed class LimitPreview(CoreDbContext db)
{
    /// <summary>How many scopes per rule are listed, worst first (concentration has one per customer).</summary>
    public const int WorstScopes = 5;

    public async Task<IReadOnlyList<LimitRuleDto>> EvaluateAsync(
        IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>> measured, CancellationToken ct)
    {
        var rules = await db.LimitRules.AsNoTracking().OrderBy(r => r.Type).ThenBy(r => r.Name).ToListAsync(ct);
        return [.. rules.Select(rule => Evaluate(rule, measured.GetValueOrDefault(rule.Type) ?? []))];
    }

    public static LimitRuleDto Evaluate(LimitRule rule, IReadOnlyList<MetricObservation> observations)
    {
        var ranked = observations
            .Select(o => new LimitObservationDto(o.ScopeKey, o.ScopeLabel, o.Value, LimitEvaluator.Status(rule, o.Value)))
            .OrderByDescending(o => o.Status)
            .ThenBy(o => rule.Direction == LimitDirection.AboveIsWorse ? -o.Value : o.Value)
            .ToList();
        var status = rule.Enabled && ranked.Count > 0 ? ranked[0].Status : LimitStatus.Ok;
        return new LimitRuleDto(
            rule.Id, rule.Type, rule.Name, rule.Unit, rule.Direction, rule.WarningThreshold, rule.BreachThreshold,
            rule.Enabled, status, ranked.Count, [.. ranked.Take(WorstScopes)]);
    }
}
