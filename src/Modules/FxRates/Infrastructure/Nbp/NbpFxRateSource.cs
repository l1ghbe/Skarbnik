using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Skarbnik.FxRates.Domain;

namespace Skarbnik.FxRates.Infrastructure.Nbp;

/// <summary>Where rates come from. NBP in production; tests and the fallback use other sources.</summary>
public interface IFxRateSource
{
    Task<IReadOnlyList<FxRateQuote>> GetRatesAsync(DateOnly from, DateOnly to, CancellationToken ct);
}

/// <summary>
/// NBP public API, table A (mid rates): <c>GET /api/exchangerates/tables/A/{from}/{to}/</c>.
/// Periods longer than 90 days are split; a 404 means "no table in this period" (e.g. a weekend).
/// </summary>
public sealed class NbpFxRateSource(HttpClient http) : IFxRateSource
{
    public static readonly Uri BaseAddress = new("https://api.nbp.pl/api/");

    public async Task<IReadOnlyList<FxRateQuote>> GetRatesAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var quotes = new List<FxRateQuote>();
        foreach (var (start, end) in DateRanges.Split(from, to))
        {
            var path = string.Create(
                CultureInfo.InvariantCulture,
                $"exchangerates/tables/A/{start:yyyy-MM-dd}/{end:yyyy-MM-dd}/?format=json");

            using var response = await http.GetAsync(new Uri(path, UriKind.Relative), ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                continue;
            }

            response.EnsureSuccessStatusCode();
            var tables = await response.Content.ReadFromJsonAsync<List<NbpTable>>(ct) ?? [];
            quotes.AddRange(Parse(tables));
        }

        return quotes;
    }

    /// <summary>Keeps the supported currencies; rates are read straight into <see cref="decimal"/>.</summary>
    public static IEnumerable<FxRateQuote> Parse(IEnumerable<NbpTable> tables) =>
        from table in tables
        from rate in table.Rates
        where FxCurrencies.Supported.Contains(rate.Code)
        select new FxRateQuote(rate.Code, table.EffectiveDate, rate.Mid, table.No);

    public sealed record NbpTable(
        [property: JsonPropertyName("table")] string Table,
        [property: JsonPropertyName("no")] string No,
        [property: JsonPropertyName("effectiveDate")] DateOnly EffectiveDate,
        [property: JsonPropertyName("rates")] IReadOnlyList<NbpRate> Rates);

    public sealed record NbpRate(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("mid")] decimal Mid);
}
