namespace Skarbnik.FxRates.Domain;

/// <summary>NBP answers at most 93 days per request; longer periods are split into chunks.</summary>
public static class DateRanges
{
    public const int NbpMaxDays = 90;

    public static IEnumerable<(DateOnly From, DateOnly To)> Split(DateOnly from, DateOnly to, int maxDays = NbpMaxDays)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDays, 1);
        for (var start = from; start <= to; start = start.AddDays(maxDays))
        {
            var end = start.AddDays(maxDays - 1);
            yield return (start, end < to ? end : to);
        }
    }
}
