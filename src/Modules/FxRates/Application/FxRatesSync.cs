using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Time;
using Skarbnik.FxRates.Infrastructure.Nbp;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.FxRates.Application;

/// <summary>
/// One synchronisation run: load every NBP table after the newest stored one (or the whole backfill
/// period if nothing is stored) up to today. If NBP is unreachable, the stored rates — at worst the
/// fallback snapshot loaded by the migrator — stay in use and the freshness check reports it.
/// </summary>
public sealed partial class FxRatesSync(
    FxRatesDbContext db,
    IFxRateSource source,
    IBusinessClock clock,
    TimeProvider time,
    IOptions<FxRatesOptions> options,
    ILogger<FxRatesSync> logger)
{
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var latest = await FxRateIngestion.LatestTableDateAsync(db, ct);
        if (Window(latest, today, options.Value.BackfillMonths) is not { } window)
        {
            return 0;
        }

        var from = window.From;

        try
        {
            var quotes = await source.GetRatesAsync(from, today, ct);
            var added = await FxRateIngestion.StoreAsync(db, quotes, time.GetUtcNow(), ct);
            LogSynced(added, from, today);
            return added;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            LogSourceUnavailable(ex.GetType().Name, latest);
            return 0;
        }
    }

    /// <summary>
    /// The period to fetch: from the day after the newest stored table (never earlier than the backfill
    /// start) to today; null when there is nothing to fetch.
    /// </summary>
    public static (DateOnly From, DateOnly To)? Window(DateOnly? latest, DateOnly today, int backfillMonths)
    {
        var backfillStart = today.AddMonths(-backfillMonths);
        var from = latest is { } l && l.AddDays(1) > backfillStart ? l.AddDays(1) : backfillStart;
        return from > today ? null : (from, today);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "FX rates synced: {Added} new rate(s) for {From}..{To}")]
    private partial void LogSynced(int added, DateOnly from, DateOnly to);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FX source unavailable ({Error}); keeping stored rates, newest table {Latest}")]
    private partial void LogSourceUnavailable(string error, DateOnly? latest);
}
