using System.Globalization;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Money;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application.Calculations;

namespace Skarbnik.Corporate.Application;

/// <summary>
/// The corporate numbers limit rules watch (SPEC F4, scopes per §6.1), from the same calculations as the dashboard:
/// concentration per customer in basis points, the 13-week forecast minimum company-wide in grosze.
/// </summary>
public sealed class CorporateLimitMetrics(ICorporateReadModel data, IFxRateTableProvider fx, IBusinessClock clock)
    : ILimitMetricSource
{
    public async Task<IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>>> MeasureAsync(CancellationToken ct) =>
        Measure(await data.LoadAsync(ct), await fx.GetAsync(ct), clock.Today);

    /// <summary>The same measurement for any data and rates — the live ones, or a what-if scenario's (SPEC F5).</summary>
    public static IReadOnlyDictionary<LimitRuleType, IReadOnlyList<MetricObservation>> Measure(
        CorporateSnapshot snapshot, FxRateTable rates, DateOnly today)
    {
        var names = snapshot.Counterparties.ToDictionary(c => c.Id, c => c.Name);

        var concentration = Concentration.Calculate(snapshot.Invoices, rates, today)
            .Select(s => new MetricObservation(
                s.CustomerId.ToString("D", CultureInfo.InvariantCulture),
                names.GetValueOrDefault(s.CustomerId, "Unknown customer"),
                BasisPoints(s.Share)))
            .ToList();

        var forecast = CashForecast.Calculate(snapshot.Invoices, snapshot.BankBalances, snapshot.RecurringOutflows, rates, today);

        return new Dictionary<LimitRuleType, IReadOnlyList<MetricObservation>>
        {
            [LimitRuleType.CustomerConcentration] = concentration,
            [LimitRuleType.MinForecastCash] = [new MetricObservation(LimitScopes.Company, "Company", forecast.MinimumPlnMinor)],
        };
    }

    /// <summary>Share 0..1 → basis points, rounded once, half to even (SPEC §6.1 rounding).</summary>
    public static long BasisPoints(decimal share) => MinorUnits.Round(share * 10_000m);
}
