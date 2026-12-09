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

    /// <summary>Like <see cref="OnOrBefore"/>, but a missing rate is a data error, not a silent zero.</summary>
    public FxRatePoint Require(string currency, DateOnly date) =>
        OnOrBefore(currency, date)
        ?? throw new InvalidOperationException($"No NBP rate for {currency} on or before {date:yyyy-MM-dd}.");
}
