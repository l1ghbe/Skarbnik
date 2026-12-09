using System.Text.Json;
using Skarbnik.FxRates.Infrastructure.Nbp;
using Xunit;

namespace Skarbnik.FxRates.Tests;

public sealed class NbpParsingTests
{
    // Shape of a real response from /api/exchangerates/tables/A/... (trimmed to three currencies).
    private const string Response = """
        [{"table":"A","no":"238/A/NBP/2026","effectiveDate":"2026-12-08","rates":[
          {"currency":"dolar amerykański","code":"USD","mid":4.0913},
          {"currency":"euro","code":"EUR","mid":4.4382},
          {"currency":"frank szwajcarski","code":"CHF","mid":4.7311}]}]
        """;

    [Fact]
    public void Keeps_only_supported_currencies_with_exact_decimal_rates()
    {
        var tables = JsonSerializer.Deserialize<List<NbpFxRateSource.NbpTable>>(Response)!;

        var quotes = NbpFxRateSource.Parse(tables).OrderBy(q => q.Currency).ToList();

        Assert.Equal(["EUR", "USD"], quotes.Select(q => q.Currency));
        Assert.Equal(4.4382m, quotes[0].MidRate); // decimal, not a binary float approximation
        Assert.Equal(4.0913m, quotes[1].MidRate);
        Assert.All(quotes, q => Assert.Equal(new DateOnly(2026, 12, 8), q.EffectiveDate));
        Assert.All(quotes, q => Assert.Equal("238/A/NBP/2026", q.TableNo));
    }
}
