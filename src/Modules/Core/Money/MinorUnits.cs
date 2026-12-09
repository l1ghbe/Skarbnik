namespace Skarbnik.Core.Money;

/// <summary>
/// SPEC §5.3 / §6.1: money is stored as integer minor units; calculations run in <see cref="decimal"/>
/// and are rounded <em>once</em>, at the end, with banker's rounding (<see cref="MidpointRounding.ToEven"/>).
/// All MVP currencies (PLN, EUR, USD) have two decimal places.
/// </summary>
public static class MinorUnits
{
    public const int Scale = 100;

    public static decimal ToMajor(long minor) => minor / (decimal)Scale;

    /// <summary>The single rounding step: a decimal amount of minor units to a whole number of them.</summary>
    public static long Round(decimal minor) => (long)Math.Round(minor, 0, MidpointRounding.ToEven);

    /// <summary>"12345.67" — the wire format for money (SPEC §5.3), invariant culture, always two decimals.</summary>
    public static string Format(long minor) =>
        ToMajor(minor).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
