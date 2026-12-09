using Skarbnik.Core.Limits.Domain;

namespace Skarbnik.Core.Limits.Application;

/// <summary>One measured value for one scope, in the unit of the rule type (<see cref="LimitRule.UnitOf"/>).</summary>
public sealed record MetricObservation(string ScopeKey, string ScopeLabel, long Value);

/// <summary>
/// Measures the metrics that limit rules watch, for the current tenant. Core does not know where the numbers come
/// from (ADR-001): the Corporate module implements this, the fund product would implement it later.
/// A type missing from the result is not measured; its active alerts resolve.
/// </summary>
public interface ILimitMetricSource
{
    Task<IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>>> MeasureAsync(CancellationToken ct);
}
