using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Xunit;

namespace Skarbnik.Core.Tests;

public sealed class MoneyAndRatesTests
{
    [Theory]
    [InlineData("0.5", 0)]   // half → nearest even
    [InlineData("1.5", 2)]
    [InlineData("2.5", 2)]
    [InlineData("-2.5", -2)]
    [InlineData("2.5000001", 3)]
    public void Rounding_is_bankers_rounding(string value, long expected) =>
        Assert.Equal(expected, MinorUnits.Round(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData(1234567, "12345.67")]
    [InlineData(-5, "-0.05")]
    [InlineData(0, "0.00")]
    public void Money_crosses_the_wire_as_an_invariant_string(long minor, string expected) =>
        Assert.Equal(expected, MinorUnits.Format(minor));

    [Fact]
    public void Weekend_uses_the_last_table_before_it()
    {
        // Out of order on purpose; 2026-12-04 is a Friday, no table on Sat 5th / Sun 6th.
        var table = new FxRateTable(
        [
            new("EUR", new DateOnly(2026, 12, 7), 4.43m, "236/A/NBP/2026"),
            new("EUR", new DateOnly(2026, 12, 3), 4.40m, "234/A/NBP/2026"),
            new("EUR", new DateOnly(2026, 12, 4), 4.41m, "235/A/NBP/2026"),
            new("USD", new DateOnly(2026, 12, 5), 9.99m, "x"),
        ]);

        Assert.Equal(4.41m, table.OnOrBefore("EUR", new DateOnly(2026, 12, 6))!.MidRate);
        Assert.Equal(4.43m, table.OnOrBefore("EUR", new DateOnly(2026, 12, 7))!.MidRate);
        Assert.Equal(4.43m, table.OnOrBefore("EUR", new DateOnly(2027, 1, 1))!.MidRate);
        Assert.Null(table.OnOrBefore("EUR", new DateOnly(2026, 12, 2)));
        Assert.Null(table.OnOrBefore("CHF", new DateOnly(2026, 12, 7)));
        Assert.Equal(1m, table.OnOrBefore("PLN", new DateOnly(2000, 1, 1))!.MidRate);
        Assert.Throws<InvalidOperationException>(() => table.Require("EUR", new DateOnly(2026, 12, 2)));
    }
}
