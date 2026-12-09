using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <param name="Months">Months of cash left, two decimals; null means "∞" (net inflow).</param>
public sealed record RunwayResult(
    long CashTodayPlnMinor,
    long InflowsPlnMinor,
    long OutflowsPlnMinor,
    long AverageMonthlyNetOutflowPlnMinor,
    decimal? Months);

/// <summary>
/// SPEC §6 "Runway (months)" = cash today / average monthly net outflow over the trailing 3 months; ∞ on net inflow.
/// Window (today − 3 months, today]. Inflows: AR paid in the window; outflows: AP paid in the window plus recurring
/// outflows falling in it. Past cash flows use the rate of the day the money moved (SPEC §6.1).
/// </summary>
public static class Runway
{
    public const int TrailingMonths = 3;

    public static RunwayResult Calculate(
        IEnumerable<Invoice> invoices,
        IEnumerable<BankBalance> balances,
        IEnumerable<RecurringOutflow> outflows,
        FxRateTable rates,
        DateOnly today)
    {
        var from = today.AddMonths(-TrailingMonths);
        bool InWindow(DateOnly d) => d > from && d <= today;

        var paid = invoices.Where(i => i.Status == InvoiceStatus.Paid && i.PaidDate is { } p && InWindow(p)).ToList();
        decimal PaidPln(InvoiceDirection direction) => paid
            .Where(i => i.Direction == direction)
            .Sum(i => Pln.Minor(i.AmountMinor, i.Currency, rates, i.PaidDate!.Value));

        var inflows = PaidPln(InvoiceDirection.AR);
        var recurring = outflows
            .SelectMany(o => CashForecast.Occurrences(o, from.AddDays(1), today)
                .Select(date => Pln.Minor(o.AmountMinor, o.Currency, rates, date)))
            .Sum();
        var outflowsTotal = PaidPln(InvoiceDirection.AP) + recurring;

        var cash = CashPosition.TodayPlnMinor(balances, rates, today);
        var monthlyNetOutflow = (outflowsTotal - inflows) / TrailingMonths;
        decimal? months = monthlyNetOutflow <= 0m
            ? null
            : Math.Round(cash / monthlyNetOutflow, 2, MidpointRounding.ToEven);

        return new RunwayResult(
            cash, MinorUnits.Round(inflows), MinorUnits.Round(outflowsTotal), MinorUnits.Round(monthlyNetOutflow), months);
    }
}
