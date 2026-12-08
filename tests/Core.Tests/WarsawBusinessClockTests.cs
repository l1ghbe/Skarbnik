using Skarbnik.Core.Time;
using Xunit;

namespace Skarbnik.Core.Tests;

/// <summary>SPEC §6.1: "today" is the business date in Europe/Warsaw, not the UTC date.</summary>
public sealed class WarsawBusinessClockTests
{
    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Theory]
    // Winter (CET, UTC+1): 23:30 UTC is already the next day in Warsaw.
    [InlineData("2026-01-14T23:30:00Z", "2026-01-15")]
    [InlineData("2026-01-14T22:59:59Z", "2026-01-14")]
    // Summer (CEST, UTC+2): 22:30 UTC is already the next day in Warsaw.
    [InlineData("2026-07-01T22:30:00Z", "2026-07-02")]
    [InlineData("2026-07-01T21:59:59Z", "2026-07-01")]
    // The night DST starts (29 March 2026, 01:00 UTC): before and after the switch.
    [InlineData("2026-03-28T22:59:59Z", "2026-03-28")]
    [InlineData("2026-03-28T23:00:00Z", "2026-03-29")]
    public void Today_is_the_Warsaw_calendar_date(string utc, string expected)
    {
        var clock = new WarsawBusinessClock(new FixedTime(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), clock.Today);
    }
}
