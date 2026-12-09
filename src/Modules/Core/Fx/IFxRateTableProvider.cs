namespace Skarbnik.Core.Fx;

/// <summary>
/// Supplies the current set of FX rates. Implemented by the FxRates module; consumed by modules that
/// convert money, which therefore depend on Core only (ADR-001).
/// </summary>
public interface IFxRateTableProvider
{
    Task<FxRateTable> GetAsync(CancellationToken ct);
}
