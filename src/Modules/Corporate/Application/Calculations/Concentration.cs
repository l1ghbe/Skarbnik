using Skarbnik.Core.Fx;
using Skarbnik.Core.Money;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

public sealed record CustomerShare(Guid CustomerId, long RevenuePlnMinor, decimal Share);

/// <summary>
/// SPEC §6 "Customer concentration" = revenue(customer, trailing 12 months) / total revenue (trailing 12 months).
/// Revenue = AR invoices issued in (today − 12 months, today], not cancelled, each converted at the table in
/// force on its <em>issue date</em> (revenue is fixed when earned, SPEC §6.1).
/// </summary>
public static class Concentration
{
    public static IReadOnlyList<CustomerShare> Calculate(IEnumerable<Invoice> invoices, FxRateTable rates, DateOnly today)
    {
        var from = today.AddMonths(-12);
        var revenue = invoices
            .Where(i => i.Direction == InvoiceDirection.AR
                        && i.Status != InvoiceStatus.Cancelled
                        && i.IssueDate > from && i.IssueDate <= today)
            .GroupBy(i => i.CounterpartyId)
            .Select(g => (Customer: g.Key, Pln: g.Sum(i => Pln.Minor(i.AmountMinor, i.Currency, rates, i.IssueDate))))
            .ToList();

        var total = revenue.Sum(r => r.Pln);
        if (total == 0m)
        {
            return [];
        }

        // Shares come from unrounded sums, so they add up to exactly 1 before display rounding.
        return [.. revenue
            .Select(r => new CustomerShare(r.Customer, MinorUnits.Round(r.Pln), r.Pln / total))
            .OrderByDescending(s => s.Share)
            .ThenBy(s => s.CustomerId)];
    }
}
