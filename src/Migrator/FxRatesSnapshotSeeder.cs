using System.Text.Json;
using System.Text.Json.Serialization;
using Skarbnik.FxRates.Application;
using Skarbnik.FxRates.Domain;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.Migrator;

/// <summary>
/// Fallback rates (SPEC §16 step 1.2): a committed snapshot of real NBP table A rates, loaded only
/// when the rates table is empty — so the demo works even if NBP is unreachable on first start.
/// The worker then adds newer tables; existing ones are never overwritten.
/// </summary>
internal static class FxRatesSnapshotSeeder
{
    public static readonly string DefaultPath = Path.Combine(AppContext.BaseDirectory, "SeedData", "nbp-table-a-eur-usd.json");

    public static async Task<int> SeedIfEmptyAsync(FxRatesDbContext db, string path, DateTimeOffset now, CancellationToken ct)
    {
        if (await FxRateIngestion.LatestTableDateAsync(db, ct) is not null)
        {
            return 0;
        }

        await using var stream = File.OpenRead(path);
        var snapshot = await JsonSerializer.DeserializeAsync<Snapshot>(stream, cancellationToken: ct)
            ?? throw new InvalidOperationException($"Empty FX snapshot: {path}");

        var quotes = snapshot.Rates.Select(r => new FxRateQuote(r.Currency, r.Date, r.Mid, r.Table));
        return await FxRateIngestion.StoreAsync(db, quotes, now, ct);
    }

    private sealed record Snapshot([property: JsonPropertyName("rates")] IReadOnlyList<SnapshotRate> Rates);

    private sealed record SnapshotRate(
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("mid")] decimal Mid,
        [property: JsonPropertyName("table")] string Table,
        [property: JsonPropertyName("date")] DateOnly Date);
}
