using Microsoft.EntityFrameworkCore;
using Skarbnik.FxRates.Domain;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.FxRates.Application;

/// <summary>
/// Stores rates idempotently: a (currency, date) already present is skipped, so running the same
/// ingestion twice — or after a restart — changes nothing (AGENTS.md §5).
/// </summary>
public static class FxRateIngestion
{
    public static async Task<int> StoreAsync(
        FxRatesDbContext db, IEnumerable<FxRateQuote> quotes, DateTimeOffset now, CancellationToken ct)
    {
        var incoming = Normalize(quotes);
        if (incoming.Count == 0)
        {
            return 0;
        }

        var from = incoming.Min(q => q.EffectiveDate);
        var to = incoming.Max(q => q.EffectiveDate);
        var existing = (await db.Rates
                .Where(r => r.EffectiveDate >= from && r.EffectiveDate <= to)
                .Select(r => new { r.Currency, r.EffectiveDate })
                .ToListAsync(ct))
            .Select(r => (r.Currency, r.EffectiveDate))
            .ToHashSet();

        var added = 0;
        foreach (var quote in SelectNew(incoming, existing))
        {
            db.Rates.Add(new FxRate
            {
                Currency = quote.Currency,
                EffectiveDate = quote.EffectiveDate,
                MidRate = quote.MidRate,
                TableNo = quote.TableNo,
                IngestedAt = now,
            });
            added++;
        }

        await db.SaveChangesAsync(ct);
        return added;
    }

    /// <summary>Supported currencies only, positive rates only, one quote per (currency, date).</summary>
    public static List<FxRateQuote> Normalize(IEnumerable<FxRateQuote> quotes) =>
        quotes
            .Where(q => FxCurrencies.Supported.Contains(q.Currency) && q.MidRate > 0)
            .DistinctBy(q => (q.Currency, q.EffectiveDate))
            .ToList();

    /// <summary>Quotes whose (currency, date) is not stored yet — the core of idempotent ingestion.</summary>
    public static IEnumerable<FxRateQuote> SelectNew(
        IEnumerable<FxRateQuote> quotes, IReadOnlySet<(string Currency, DateOnly EffectiveDate)> existing) =>
        quotes.Where(q => !existing.Contains((q.Currency, q.EffectiveDate)));

    /// <summary>Newest stored table date, or null if there are no rates yet.</summary>
    public static Task<DateOnly?> LatestTableDateAsync(FxRatesDbContext db, CancellationToken ct) =>
        db.Rates.MaxAsync(r => (DateOnly?)r.EffectiveDate, ct);
}
