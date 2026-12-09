namespace Skarbnik.FxRates.Domain;

/// <summary>
/// NBP table A mid rate: how many PLN one unit of <see cref="Currency"/> costs on <see cref="EffectiveDate"/>.
/// Public reference data shared by all tenants, so it deliberately has no TenantId (AGENTS.md §2 exception).
/// </summary>
public sealed class FxRate
{
    public required string Currency { get; init; }
    public required DateOnly EffectiveDate { get; init; }
    public required decimal MidRate { get; init; }
    public required string TableNo { get; init; }
    public required DateTimeOffset IngestedAt { get; init; }
}

/// <summary>Foreign currencies the MVP tracks against PLN (SPEC §6.1).</summary>
public static class FxCurrencies
{
    public static readonly IReadOnlySet<string> Supported = new HashSet<string>(StringComparer.Ordinal) { "EUR", "USD" };
}
