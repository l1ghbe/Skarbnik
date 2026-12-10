using Skarbnik.Core.Fx;
using Xunit;

namespace Skarbnik.Core.Tests;

/// <summary>SPEC F5: an FX shock moves today's and future valuations, never history.</summary>
public sealed class FxShockTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);

    private static readonly FxRateTable Table = new(
    [
        new FxRatePoint("EUR", new DateOnly(2026, 12, 1), 4.2000m, "232/A/NBP/2026"),
        new FxRatePoint("EUR", new DateOnly(2026, 12, 8), 4.2500m, "237/A/NBP/2026"),
        new FxRatePoint("USD", new DateOnly(2026, 12, 8), 3.6000m, "237/A/NBP/2026"),
    ]);

    [Fact]
    public void Today_and_later_use_the_latest_rate_times_one_plus_the_shock()
    {
        var shocked = Table.WithShock(new Dictionary<string, decimal> { ["EUR"] = -0.05m }, Today);

        Assert.Equal(4.0375m, shocked.Require("EUR", Today).MidRate);
        Assert.Equal(4.0375m, shocked.Require("EUR", Today.AddDays(60)).MidRate); // the forecast horizon
        Assert.Equal("237/A/NBP/2026" + FxRateTable.ScenarioSuffix, shocked.Require("EUR", Today).TableNo);
    }

    [Fact]
    public void History_and_unshocked_currencies_do_not_move()
    {
        var shocked = Table.WithShock(new Dictionary<string, decimal> { ["EUR"] = 0.10m }, Today);

        Assert.Equal(4.2500m, shocked.Require("EUR", Today.AddDays(-1)).MidRate);
        Assert.Equal(4.2000m, shocked.Require("EUR", new DateOnly(2026, 12, 3)).MidRate);
        Assert.Equal(3.6000m, shocked.Require("USD", Today).MidRate);
        Assert.Equal(4.2500m, Table.Require("EUR", Today).MidRate); // the original table is untouched
    }

    [Fact]
    public void A_real_table_published_today_is_replaced_by_the_shocked_rate()
    {
        var withToday = new FxRateTable([.. new[] { Today.AddDays(-1), Today }.Select(d => new FxRatePoint("EUR", d, 4.3000m, "t"))]);

        var shocked = withToday.WithShock(new Dictionary<string, decimal> { ["EUR"] = 0.03m }, Today);

        Assert.Equal(4.429m, shocked.Require("EUR", Today).MidRate);
        Assert.Equal(4.3000m, shocked.Require("EUR", Today.AddDays(-1)).MidRate);
    }

    [Fact]
    public void Several_currencies_shock_together_and_PLN_stays_one()
    {
        var shocked = Table.WithShock(new Dictionary<string, decimal> { ["EUR"] = -0.05m, ["USD"] = 0.03m, ["PLN"] = 0.5m }, Today);

        Assert.Equal(3.708m, shocked.Require("USD", Today).MidRate);
        Assert.Equal(1m, shocked.Require("PLN", Today).MidRate);
    }
}
