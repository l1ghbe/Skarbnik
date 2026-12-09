namespace Skarbnik.FxRates.Domain;

/// <summary>
/// SPEC §13: rates are stale when the newest NBP table is older than 2 business days.
/// Business days are Monday–Friday; Polish public holidays are not modelled in the MVP,
/// so a long holiday weekend can briefly report "stale".
/// </summary>
public static class FxFreshness
{
    public const int MaxBusinessDays = 2;

    public static int BusinessDaysBetween(DateOnly from, DateOnly to)
    {
        var days = 0;
        for (var d = from.AddDays(1); d <= to; d = d.AddDays(1))
        {
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                days++;
            }
        }

        return days;
    }

    public static bool IsStale(DateOnly? latestTable, DateOnly today) =>
        latestTable is not { } latest || BusinessDaysBetween(latest, today) > MaxBusinessDays;
}
