using Skarbnik.Core.Limits.Domain;

namespace Skarbnik.Corporate.DemoData;

/// <summary>
/// The demo tenant's two P0 rules (SPEC F4). Thresholds are chosen against the demo data so the demo shows both
/// levels: the anchor customer (~40% of revenue) breaches the concentration limit, and the forecast minimum
/// (~1.26 M PLN) is a warning. <c>DemoLimitRulesTests</c> fails if the demo data drifts away from that.
/// </summary>
public static class DemoLimitRules
{
    public static readonly IReadOnlyList<(LimitRuleType Type, string Name, long Warning, long Breach)> Defaults =
    [
        (LimitRuleType.CustomerConcentration, "Single customer share of revenue", 2_500, 3_500), // 25% / 35%
        (LimitRuleType.MinForecastCash, "Lowest cash in the 13-week forecast", 150_000_000, 100_000_000), // 1.5 M / 1.0 M PLN
    ];
}
