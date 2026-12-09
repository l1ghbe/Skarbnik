using System.Globalization;
using System.Text.Json;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.DemoData;
using Xunit;

namespace Skarbnik.Corporate.Tests;

/// <summary>The metrics limits watch, on the demo company with real NBP rates, against the demo rules.</summary>
public sealed class DemoLimitRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DemoDataSet Data = DemoDataGenerator.Generate(Today, Tenants.Demo);
    private static readonly FxRateTable Rates = LoadSnapshot();

    private static FxRateTable LoadSnapshot()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "nbp-table-a-eur-usd.json")));
        return new FxRateTable(doc.RootElement.GetProperty("rates").EnumerateArray().Select(r => new FxRatePoint(
            r.GetProperty("currency").GetString()!,
            DateOnly.Parse(r.GetProperty("date").GetString()!, CultureInfo.InvariantCulture),
            r.GetProperty("mid").GetDecimal(),
            r.GetProperty("table").GetString()!)));
    }

    private static async Task<IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>>> Measure() =>
        await new CorporateLimitMetrics(new Snapshot(), new Fixed(), new Clock()).MeasureAsync(TestContext.Current.CancellationToken);

    private static LimitRule Rule(LimitRuleType type)
    {
        var d = DemoLimitRules.Defaults.Single(r => r.Type == type);
        return LimitRule.Create(Tenants.Demo, type, d.Name, d.Warning, d.Breach);
    }

    [Fact]
    public async Task Metrics_match_the_dashboard_calculations()
    {
        var measured = await Measure();

        var shares = measured[LimitRuleType.CustomerConcentration];
        var top = Concentration.Calculate(Data.Invoices, Rates, Today)[0];
        Assert.Equal(CorporateLimitMetrics.BasisPoints(top.Share), shares.Max(s => s.Value));
        Assert.Equal(top.CustomerId.ToString(), shares.MaxBy(s => s.Value)!.ScopeKey);

        var company = Assert.Single(measured[LimitRuleType.MinForecastCash]);
        var forecast = CashForecast.Calculate(Data.Invoices, Data.BankBalances, Data.RecurringOutflows, Rates, Today);
        Assert.Equal((LimitScopes.Company, forecast.MinimumPlnMinor), (company.ScopeKey, company.Value));
    }

    [Fact]
    public async Task Demo_rules_show_a_concentration_breach_and_a_cash_warning()
    {
        var measured = await Measure();

        var anchor = measured[LimitRuleType.CustomerConcentration].MaxBy(s => s.Value)!;
        Assert.Equal("Nordhafen Logistik GmbH", anchor.ScopeLabel);
        Assert.Equal(LimitStatus.Breach, LimitEvaluator.Status(Rule(LimitRuleType.CustomerConcentration), anchor.Value));

        var cash = measured[LimitRuleType.MinForecastCash][0];
        Assert.Equal(LimitStatus.Warning, LimitEvaluator.Status(Rule(LimitRuleType.MinForecastCash), cash.Value));
    }

    [Theory]
    [InlineData("0.40004", 4_000)]
    [InlineData("0.400050", 4_000)] // half to even
    [InlineData("0.400150", 4_002)]
    public void Shares_become_basis_points_rounded_half_to_even(string share, long expected) =>
        Assert.Equal(expected, CorporateLimitMetrics.BasisPoints(decimal.Parse(share, CultureInfo.InvariantCulture)));

    private sealed class Snapshot : ICorporateReadModel
    {
        public Task<CorporateSnapshot> LoadAsync(CancellationToken ct) =>
            Task.FromResult(new CorporateSnapshot(Data.Counterparties, Data.Invoices, Data.BankBalances, Data.RecurringOutflows));
    }

    private sealed class Fixed : IFxRateTableProvider
    {
        public Task<FxRateTable> GetAsync(CancellationToken ct) => Task.FromResult(Rates);
    }

    private sealed class Clock : IBusinessClock
    {
        public DateOnly Today => DemoLimitRulesTests.Today;
    }
}
