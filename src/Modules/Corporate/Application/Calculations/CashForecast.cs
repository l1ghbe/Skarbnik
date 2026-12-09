using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>One forecast week, all amounts in PLN minor units. Closing = opening + receipts − payables − outflows.</summary>
public sealed record ForecastWeek(
    int Week,
    DateOnly Start,
    DateOnly End,
    long OpeningPlnMinor,
    long ReceiptsPlnMinor,
    long PayablesPlnMinor,
    long RecurringOutflowsPlnMinor,
    long ClosingPlnMinor);

public sealed record Forecast(IReadOnlyList<ForecastWeek> Weeks)
{
    /// <summary>The lowest closing balance over the horizon (KPI and the MinForecastCash rule).</summary>
    public long MinimumPlnMinor => Weeks.Min(w => w.ClosingPlnMinor);
}

/// <summary>
/// SPEC §6 "13-week forecast": week by week, opening cash + expected receipts − AP due − recurring outflows,
/// in PLN at the latest NBP table. ISO weeks Monday–Sunday, week 1 = the current week (SPEC §6.1).
/// Conservative by design (SPEC §6.1):
/// - a receivable whose expected receipt date has already passed is left out (it is reported as overdue);
/// - a payable already past due is due now, in week 1;
/// - recurring outflows count from today (earlier days of the current week are assumed paid).
/// Each week's components are rounded once; the closing balance is built from the rounded components,
/// so every week reconciles to the grosz.
/// </summary>
public static class CashForecast
{
    public const int Weeks = 13;

    public static Forecast Calculate(
        IEnumerable<Invoice> invoices,
        IEnumerable<BankBalance> balances,
        IEnumerable<RecurringOutflow> outflows,
        FxRateTable rates,
        DateOnly today)
    {
        var invoiceList = invoices.ToList();
        var outflowList = outflows.ToList();
        var medians = PaymentDelay.MedianByCustomer(invoiceList, today);
        var open = invoiceList.Where(i => i.Status == InvoiceStatus.Open).ToList();
        var week1Start = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); // Monday

        decimal ToPln(long minor, Currency currency) => Pln.Minor(minor, currency, rates, today);

        var weeks = new List<ForecastWeek>(Weeks);
        var opening = CashPosition.TodayPlnMinor(balances, rates, today);
        for (var w = 1; w <= Weeks; w++)
        {
            var start = week1Start.AddDays(7 * (w - 1));
            var end = start.AddDays(6);
            bool InWeek(DateOnly d) => d >= start && d <= end;

            var receipts = MinorUnits.Round(open
                .Where(i => i.Direction == InvoiceDirection.AR)
                .Select(i => (Invoice: i, Expected: PaymentDelay.ExpectedReceipt(i, medians)))
                .Where(x => x.Expected >= today && InWeek(x.Expected))
                .Sum(x => ToPln(x.Invoice.AmountMinor, x.Invoice.Currency)));

            var payables = MinorUnits.Round(open
                .Where(i => i.Direction == InvoiceDirection.AP && InWeek(Max(i.DueDate, today)))
                .Sum(i => ToPln(i.AmountMinor, i.Currency)));

            var recurring = MinorUnits.Round(outflowList
                .SelectMany(o => Occurrences(o, Max(start, today), end).Select(_ => o))
                .Sum(o => ToPln(o.AmountMinor, o.Currency)));

            var closing = opening + receipts - payables - recurring;
            weeks.Add(new ForecastWeek(w, start, end, opening, receipts, payables, recurring, closing));
            opening = closing;
        }

        return new Forecast(weeks);
    }

    /// <summary>Dates in [from, to] on which a monthly outflow falls (its DayOfMonth is 1–28, so every month has it).</summary>
    public static IEnumerable<DateOnly> Occurrences(RecurringOutflow outflow, DateOnly from, DateOnly to)
    {
        for (var month = new DateOnly(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
        {
            var date = month.AddDays(outflow.DayOfMonth - 1);
            if (date >= from && date <= to)
            {
                yield return date;
            }
        }
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
