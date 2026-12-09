using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Fx;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.FxRates.Application;

/// <summary>
/// Reads every stored NBP rate (~800 rows for the demo period) into an immutable table per request.
/// Cheap enough without a cache in slice 1; caching arrives with live updates in slice 2.
/// </summary>
internal sealed class DbFxRateTableProvider(FxRatesDbContext db) : IFxRateTableProvider
{
    public async Task<FxRateTable> GetAsync(CancellationToken ct)
    {
        var rates = await db.Rates
            .AsNoTracking()
            .Select(r => new FxRatePoint(r.Currency, r.EffectiveDate, r.MidRate, r.TableNo))
            .ToListAsync(ct);
        return new FxRateTable(rates);
    }
}
