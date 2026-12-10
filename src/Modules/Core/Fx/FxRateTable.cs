namespace Skarbnik.Core.Fx;

/// <summary>One NBP mid rate: PLN per one unit of <see cref="Currency"/>, valid from <see cref="EffectiveDate"/>.</summary>
public sealed record FxRatePoint(string Currency, DateOnly EffectiveDate, decimal MidRate, string TableNo);

/// <summary>
/// Immutable set of FX rates used by calculations. Rates are passed in as data, so calculations stay pure
/// and modules do not depend on the FxRates module (ADR-001).
/// SPEC §6.1: on a date without a table (weekend, holiday) the most recent table <em>before</em> it applies.
/// </summary>
public sealed class FxRateTable
{
    public const string BaseCurrency = "PLN";

    /// <summary>Marks rate points that exist only in a what-if scenario (SPEC F5), never in NBP data.</summary>
    public const string ScenarioSuffix = " (scenario)";

    private readonly Dictionary<string, FxRatePoint[]> _byCurrency;

    public FxRateTable(IEnumerable<FxRatePoint> rates)
    {
        _byCurrency = rates
            .GroupBy(r => r.Currency, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.DistinctBy(r => r.EffectiveDate).OrderBy(r => r.EffectiveDate).ToArray(),
                StringComparer.Ordinal);
    }

    /// <summary>The rate in force on <paramref name="date"/>; PLN is always 1. Null if no table is that old.</summary>
    public FxRatePoint? OnOrBefore(string currency, DateOnly date)
    {
        if (currency == BaseCurrency)
        {
            return new FxRatePoint(BaseCurrency, date, 1m, "-");
        }

        if (!_byCurrency.TryGetValue(currency, out var points))
        {
            return null;
        }

        // Binary search for the last point with EffectiveDate <= date.
        int lo = 0, hi = points.Length - 1, found = -1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) / 2);
            if (points[mid].EffectiveDate <= date)
            {
                found = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return found < 0 ? null : points[found];
    }

    /// <summary>
    /// What-if (SPEC F5): from <paramref name="today"/> on, each shocked currency costs its latest rate × (1 + shock),
    /// e.g. EUR −5% → shock −0.05. Rates before today stay as they were, so history (revenue booked at the rate of
    /// its day) does not change — only what is valued today or later. Returns a new table; this one is untouched.
    /// </summary>
    public FxRateTable WithShock(IReadOnlyDictionary<string, decimal> shocks, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(shocks);
        var shocked = shocks
            .Where(s => s.Key != BaseCurrency)
            .Select(s =>
            {
                var latest = Require(s.Key, today);
                return new FxRatePoint(s.Key, today, latest.MidRate * (1m + s.Value), latest.TableNo + ScenarioSuffix);
            })
            .ToList();
        var replaced = shocked.Select(p => p.Currency).ToHashSet(StringComparer.Ordinal);
        var kept = _byCurrency.Values
            .SelectMany(points => points)
            .Where(p => !(replaced.Contains(p.Currency) && p.EffectiveDate >= today));
        return new FxRateTable(kept.Concat(shocked));
    }

    /// <summary>Like <see cref="OnOrBefore"/>, but a missing rate is a data error, not a silent zero.</summary>
    public FxRatePoint Require(string currency, DateOnly date) =>
        OnOrBefore(currency, date)
        ?? throw new InvalidOperationException($"No NBP rate for {currency} on or before {date:yyyy-MM-dd}.");
}
