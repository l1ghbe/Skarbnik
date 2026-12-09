using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Application.Calculations;

/// <summary>
/// SPEC §6 "Expected receipt date" = dueDate + the customer's median historical payment delay (0 if no history).
/// Delay = paidDate − dueDate in days, signed: paying early counts as a negative delay. With an even number of
/// payments the median is the mean of the two middle values, rounded to a whole day with ToEven (SPEC §6.1).
/// </summary>
public static class PaymentDelay
{
    public static IReadOnlyDictionary<Guid, int> MedianByCustomer(IEnumerable<Invoice> invoices, DateOnly today) =>
        invoices
            .Where(i => i.Direction == InvoiceDirection.AR && i.Status == InvoiceStatus.Paid
                        && i.PaidDate is { } paid && paid <= today)
            .GroupBy(i => i.CounterpartyId)
            .ToDictionary(g => g.Key, g => Median([.. g.Select(i => i.PaidDate!.Value.DayNumber - i.DueDate.DayNumber)]));

    public static int Median(IReadOnlyList<int> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.Order().ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[mid]
            : (int)Math.Round((sorted[mid - 1] + sorted[mid]) / 2m, MidpointRounding.ToEven);
    }

    public static DateOnly ExpectedReceipt(Invoice receivable, IReadOnlyDictionary<Guid, int> medians) =>
        receivable.DueDate.AddDays(medians.GetValueOrDefault(receivable.CounterpartyId));
}
