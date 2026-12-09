using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>SPEC §6 "Overdue": an open invoice with <c>dueDate &lt; today</c>.</summary>
public static class Overdue
{
    public static bool IsOverdue(Invoice invoice, DateOnly today) =>
        invoice.Status == InvoiceStatus.Open && invoice.DueDate < today;

    /// <summary>Days past the due date; 0 for anything not overdue.</summary>
    public static int DaysOverdue(Invoice invoice, DateOnly today) =>
        IsOverdue(invoice, today) ? today.DayNumber - invoice.DueDate.DayNumber : 0;

    /// <summary>Total overdue receivables in PLN at the latest rates (dashboard KPI, SPEC F1).</summary>
    public static long ReceivablesPlnMinor(IEnumerable<Invoice> invoices, FxRateTable rates, DateOnly today) =>
        MinorUnits.Round(invoices
            .Where(i => i.Direction == InvoiceDirection.AR && IsOverdue(i, today))
            .Sum(i => Pln.Minor(i.AmountMinor, i.Currency, rates, today)));
}
