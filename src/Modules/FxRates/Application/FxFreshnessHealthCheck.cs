using Microsoft.Extensions.Diagnostics.HealthChecks;
using Skarbnik.Core.Time;
using Skarbnik.FxRates.Domain;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.FxRates.Application;

/// <summary>
/// SPEC §13: readiness reports stale FX rates as Degraded (HTTP 200), not Unhealthy —
/// the app still works with yesterday's rates, it just says so.
/// </summary>
internal sealed class FxFreshnessHealthCheck(FxRatesDbContext db, IBusinessClock clock) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var latest = await FxRateIngestion.LatestTableDateAsync(db, cancellationToken);
        return FxFreshness.IsStale(latest, clock.Today)
            ? HealthCheckResult.Degraded($"Newest NBP table: {latest?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "none"}")
            : HealthCheckResult.Healthy();
    }
}
