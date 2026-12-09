using Skarbnik.Core.Limits.Domain;
using Xunit;

namespace Skarbnik.Core.Tests;

/// <summary>SPEC F4: thresholds, direction and hysteresis (5% of the threshold).</summary>
public sealed class LimitEvaluatorTests
{
    // Concentration: warning 25.00%, breach 35.00% (basis points). Clear levels: 23.75% and 33.25%.
    private static readonly LimitRule Share = LimitRule.Create(Guid.NewGuid(), LimitRuleType.CustomerConcentration, "share", 2_500, 3_500);

    // Cash: warning 1 500 000 PLN, breach 1 000 000 PLN (grosze). Clear levels: 1 575 000 and 1 050 000 PLN.
    private static readonly LimitRule Cash = LimitRule.Create(Guid.NewGuid(), LimitRuleType.MinForecastCash, "cash", 150_000_000, 100_000_000);

    [Theory]
    [InlineData(2_500, LimitStatus.Ok)]       // exactly at the limit is not beyond it ("> X%")
    [InlineData(2_501, LimitStatus.Warning)]
    [InlineData(3_500, LimitStatus.Warning)]
    [InlineData(3_501, LimitStatus.Breach)]
    [InlineData(10_000, LimitStatus.Breach)]
    public void Above_is_worse_for_concentration(long observed, LimitStatus expected) =>
        Assert.Equal(expected, LimitEvaluator.Status(Share, observed));

    [Theory]
    [InlineData(150_000_000, LimitStatus.Ok)] // "< X PLN"
    [InlineData(149_999_999, LimitStatus.Warning)]
    [InlineData(100_000_000, LimitStatus.Warning)]
    [InlineData(99_999_999, LimitStatus.Breach)]
    [InlineData(-5_000_000, LimitStatus.Breach)] // a negative forecast is the worst case
    public void Below_is_worse_for_forecast_cash(long observed, LimitStatus expected) =>
        Assert.Equal(expected, LimitEvaluator.Status(Cash, observed));

    [Theory]
    // No alert yet: plain thresholds.
    [InlineData(2_400, null, null)]
    [InlineData(2_600, null, AlertSeverity.Warning)]
    [InlineData(3_600, null, AlertSeverity.Breach)]
    // Warning alert: stays until the share is at or below 23.75%.
    [InlineData(2_450, AlertSeverity.Warning, AlertSeverity.Warning)]
    [InlineData(2_376, AlertSeverity.Warning, AlertSeverity.Warning)]
    [InlineData(2_375, AlertSeverity.Warning, null)]
    [InlineData(3_600, AlertSeverity.Warning, AlertSeverity.Breach)]
    // Breach alert: stays a breach until at or below 33.25%, then follows the warning level.
    [InlineData(3_400, AlertSeverity.Breach, AlertSeverity.Breach)]
    [InlineData(3_325, AlertSeverity.Breach, AlertSeverity.Warning)]
    [InlineData(2_450, AlertSeverity.Breach, AlertSeverity.Warning)] // below the warning level but within its margin
    [InlineData(2_000, AlertSeverity.Breach, null)]                 // a big drop resolves straight away
    public void Hysteresis_for_concentration(long observed, AlertSeverity? current, AlertSeverity? expected) =>
        Assert.Equal(expected, LimitEvaluator.Target(Share, observed, current));

    [Theory]
    [InlineData(155_000_000, AlertSeverity.Warning, AlertSeverity.Warning)] // above 1.5 M but below 1.575 M
    [InlineData(157_500_000, AlertSeverity.Warning, null)]
    [InlineData(104_000_000, AlertSeverity.Breach, AlertSeverity.Breach)]   // above 1.0 M but below 1.05 M
    [InlineData(105_000_000, AlertSeverity.Breach, AlertSeverity.Warning)]
    [InlineData(99_000_000, AlertSeverity.Warning, AlertSeverity.Breach)]
    public void Hysteresis_for_forecast_cash(long observed, AlertSeverity? current, AlertSeverity? expected) =>
        Assert.Equal(expected, LimitEvaluator.Target(Cash, observed, current));

    [Fact]
    public void Clear_level_rounds_the_margin_half_to_even()
    {
        Assert.Equal(2_375, LimitEvaluator.ClearLevel(LimitDirection.AboveIsWorse, 2_500));
        Assert.Equal(20, LimitEvaluator.ClearLevel(LimitDirection.AboveIsWorse, 21)); // 1.05 → 1
        Assert.Equal(32, LimitEvaluator.ClearLevel(LimitDirection.AboveIsWorse, 30 + 4)); // 1.7 → 2
    }

    [Theory]
    [InlineData(LimitRuleType.CustomerConcentration, 3_500, 2_500)] // warning after breach
    [InlineData(LimitRuleType.MinForecastCash, 100, 200)]           // warning below breach
    [InlineData(LimitRuleType.CustomerConcentration, 0, 2_500)]
    [InlineData(LimitRuleType.CustomerConcentration, 2_500, 10_001)]
    public void Invalid_rules_are_rejected(LimitRuleType type, long warning, long breach) =>
        Assert.Throws<LimitRuleException>(() => LimitRule.Create(Guid.NewGuid(), type, "rule", warning, breach));
}
