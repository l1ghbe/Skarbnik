namespace Skarbnik.FxRates.Domain;

/// <summary>
/// SPEC §6 / §6.1: convert with the NBP table for the date, or — on weekends and holidays, when NBP
/// publishes no table — the most recent table <em>before</em> that date.
/// </summary>
public static class FxRateLookup
{
    /// <param name="rates">Rates of one currency, any order.</param>
    /// <returns>The rate effective on or before <paramref name="date"/>, or null if none is that old.</returns>
    public static FxRate? OnOrBefore(IEnumerable<FxRate> rates, string currency, DateOnly date) =>
        rates
            .Where(r => r.Currency == currency && r.EffectiveDate <= date)
            .MaxBy(r => r.EffectiveDate);
}
