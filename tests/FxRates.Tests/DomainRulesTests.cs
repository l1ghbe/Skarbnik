using Skarbnik.FxRates.Application;
using Skarbnik.FxRates.Domain;
using Xunit;

namespace Skarbnik.FxRates.Tests;

public sealed class DomainRulesTests
{
    private static FxRate Rate(string currency, DateOnly date, decimal mid) => new()
    {
        Currency = currency,
        EffectiveDate = date,
        MidRate = mid,
        TableNo = "x",
        IngestedAt = DateTimeOffset.UnixEpoch,
    };

    [Fact]
    public void Ranges_are_split_into_chunks_NBP_accepts()
    {
        var chunks = DateRanges.Split(new DateOnly(2025, 1, 1), new DateOnly(2025, 7, 1)).ToList();

        Assert.Equal(3, chunks.Count);
        Assert.Equal(new DateOnly(2025, 1, 1), chunks[0].From);
        Assert.Equal(new DateOnly(2025, 3, 31), chunks[0].To);       // 90 days inclusive
        Assert.Equal(chunks[0].To.AddDays(1), chunks[1].From);        // no gaps, no overlaps
        Assert.Equal(new DateOnly(2025, 7, 1), chunks[^1].To);
        Assert.All(chunks, c => Assert.InRange(c.To.DayNumber - c.From.DayNumber + 1, 1, DateRanges.NbpMaxDays));
    }

    [Fact]
    public void Single_day_range_is_one_chunk()
    {
        var day = new DateOnly(2026, 12, 8);
        Assert.Equal([(day, day)], DateRanges.Split(day, day));
    }

    [Fact]
    public void Weekend_uses_the_last_table_before_it()
    {
        // 2026-12-04 is a Friday; no NBP table on Saturday 5th or Sunday 6th.
        FxRate[] rates =
        [
            Rate("EUR", new DateOnly(2026, 12, 3), 4.40m),
            Rate("EUR", new DateOnly(2026, 12, 4), 4.41m),
            Rate("USD", new DateOnly(2026, 12, 5), 9.99m), // other currency must be ignored
            Rate("EUR", new DateOnly(2026, 12, 7), 4.43m),
        ];

        Assert.Equal(4.41m, FxRateLookup.OnOrBefore(rates, "EUR", new DateOnly(2026, 12, 6))!.MidRate);
        Assert.Equal(4.43m, FxRateLookup.OnOrBefore(rates, "EUR", new DateOnly(2026, 12, 7))!.MidRate);
        Assert.Null(FxRateLookup.OnOrBefore(rates, "EUR", new DateOnly(2026, 12, 2)));
    }

    [Theory]
    [InlineData("2026-12-04", "2026-12-07", false)] // Fri table, Monday: 1 business day
    [InlineData("2026-12-04", "2026-12-08", false)] // Tuesday: 2 business days
    [InlineData("2026-12-04", "2026-12-09", true)]  // Wednesday: 3 business days → stale
    [InlineData("2026-12-08", "2026-12-08", false)]
    public void Freshness_counts_business_days_only(string latest, string today, bool stale) =>
        Assert.Equal(stale, FxFreshness.IsStale(DateOnly.Parse(latest, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void No_rates_at_all_is_stale() => Assert.True(FxFreshness.IsStale(null, new DateOnly(2026, 12, 8)));

    [Fact]
    public void Ingestion_adds_only_rates_not_stored_yet()
    {
        var d = new DateOnly(2026, 12, 8);
        FxRateQuote[] quotes =
        [
            new("EUR", d, 4.4382m, "238/A/NBP/2026"),
            new("EUR", d, 4.4382m, "238/A/NBP/2026"),  // duplicate in the same batch
            new("USD", d, 4.0913m, "238/A/NBP/2026"),
            new("CHF", d, 4.7311m, "238/A/NBP/2026"),  // unsupported
            new("USD", d.AddDays(-1), 0m, "237/A/NBP/2026"), // invalid
        ];
        var existing = new HashSet<(string, DateOnly)> { ("EUR", d) };

        var added = FxRateIngestion.SelectNew(FxRateIngestion.Normalize(quotes), existing).ToList();

        Assert.Equal([("USD", d)], added.Select(q => (q.Currency, q.EffectiveDate)));
        // Running again after storing them adds nothing: idempotent.
        existing.Add(("USD", d));
        Assert.Empty(FxRateIngestion.SelectNew(FxRateIngestion.Normalize(quotes), existing));
    }

    [Fact]
    public void Sync_window_backfills_when_empty_and_continues_after_the_newest_table()
    {
        var today = new DateOnly(2026, 12, 9);

        Assert.Equal((new DateOnly(2025, 5, 9), today), FxRatesSync.Window(null, today, 19));
        Assert.Equal((new DateOnly(2026, 12, 9), today), FxRatesSync.Window(new DateOnly(2026, 12, 8), today, 19));
        Assert.Null(FxRatesSync.Window(today, today, 19));
        // A very old newest table never pulls history beyond the backfill period.
        Assert.Equal((new DateOnly(2025, 5, 9), today), FxRatesSync.Window(new DateOnly(2020, 1, 1), today, 19));
    }
}
