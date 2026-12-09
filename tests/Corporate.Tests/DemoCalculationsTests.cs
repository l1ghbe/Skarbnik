using System.Globalization;
using System.Text.Json;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Application.Calculations;
using Skarbnik.Corporate.DemoData;
using Xunit;

namespace Skarbnik.Corporate.Tests;

/// <summary>The calculations on the full demo company with real NBP rates: the story SPEC §1.1 tells.</summary>
public sealed class DemoCalculationsTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DemoDataSet Data = DemoDataGenerator.Generate(Today, Tenants.Demo);

    private static readonly FxRateTable NbpRates = LoadSnapshot();

    private static FxRateTable LoadSnapshot()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "nbp-table-a-eur-usd.json")));
        return new FxRateTable(doc.RootElement.GetProperty("rates").EnumerateArray().Select(r => new FxRatePoint(
            r.GetProperty("currency").GetString()!,
            DateOnly.Parse(r.GetProperty("date").GetString()!, CultureInfo.InvariantCulture),
            r.GetProperty("mid").GetDecimal(),
            r.GetProperty("table").GetString()!)));
    }

    [Fact]
    public void Anchor_customer_holds_about_40_percent_of_revenue()
    {
        var top = Concentration.Calculate(Data.Invoices, NbpRates, Today)[0];
        var anchor = Data.Counterparties.Single(c => c.Name == "Nordhafen Logistik GmbH");

        Assert.Equal(anchor.Id, top.CustomerId);
        Assert.InRange(top.Share, 0.35m, 0.45m);
    }

    [Fact]
    public void Every_metric_computes_on_the_demo_data()
    {
        var forecast = CashForecast.Calculate(Data.Invoices, Data.BankBalances, Data.RecurringOutflows, NbpRates, Today);
        var runway = Runway.Calculate(Data.Invoices, Data.BankBalances, Data.RecurringOutflows, NbpRates, Today);
        var exposure = FxExposure.Calculate(Data.Invoices, Data.BankBalances, NbpRates, Today);

        Assert.Equal(13, forecast.Weeks.Count);
        Assert.True(Overdue.ReceivablesPlnMinor(Data.Invoices, NbpRates, Today) > 0);
        Assert.Equal(2, exposure.Count);
        Assert.True(runway.CashTodayPlnMinor > 0);
    }
}
