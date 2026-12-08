namespace Skarbnik.Core.Time;

/// <summary>
/// The single place where "today" is decided (SPEC §6.1): the business date in Europe/Warsaw.
/// Timestamps are stored in UTC; only this clock converts them to a business date.
/// </summary>
public interface IBusinessClock
{
    DateOnly Today { get; }
}

/// <summary>Business clock for Europe/Warsaw on top of <see cref="TimeProvider"/>, so tests can pin the time.</summary>
public sealed class WarsawBusinessClock(TimeProvider time) : IBusinessClock
{
    // IANA id; needs tzdata in the container image (the "-extra" chiseled images ship it).
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Warsaw).DateTime);
}
