using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.DemoData;
using Skarbnik.Corporate.Domain;
using Xunit;

namespace Skarbnik.Corporate.Tests;

/// <summary>The demo company must look like SPEC §1.1 / F9 describes and obey the domain invariants.</summary>
public sealed class DemoDataGeneratorTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DemoDataSet Data = DemoDataGenerator.Generate(Today, Tenants.Demo);

    // Approximate rates used ONLY to check the shape of the generated data; real conversions use NBP rates (step 1.2).
    private static decimal ApproxPln(Invoice invoice) => invoice.AmountMinor * invoice.Currency switch
    {
        Currency.PLN => 1m,
        Currency.EUR => 4.25m,
        Currency.USD => 3.95m,
        _ => throw new ArgumentOutOfRangeException(nameof(invoice)),
    };

    [Fact]
    public void Same_seed_and_date_give_identical_data()
    {
        var again = DemoDataGenerator.Generate(Today, Tenants.Demo);

        Assert.Equal(Data.Invoices.Count, again.Invoices.Count);
        Assert.True(Data.Invoices.Zip(again.Invoices).All(pair =>
            pair.First.Id == pair.Second.Id &&
            pair.First.AmountMinor == pair.Second.AmountMinor &&
            pair.First.IssueDate == pair.Second.IssueDate));
    }

    [Fact]
    public void About_two_thousand_invoices_over_eighteen_months()
    {
        Assert.InRange(Data.Invoices.Count, 1_800, 2_200);
        Assert.True(Data.Invoices.Min(i => i.IssueDate) >= new DateOnly(2025, 6, 1));
        Assert.True(Data.Invoices.Max(i => i.IssueDate) <= Today);
    }

    [Fact]
    public void Uses_all_three_currencies_in_both_directions()
    {
        foreach (var direction in Enum.GetValues<InvoiceDirection>())
        {
            var currencies = Data.Invoices.Where(i => i.Direction == direction).Select(i => i.Currency).Distinct();
            Assert.Equal(Enum.GetValues<Currency>().Order(), currencies.Order());
        }
    }

    [Fact]
    public void One_customer_is_about_forty_percent_of_trailing_twelve_month_revenue()
    {
        var revenue = Data.Invoices
            .Where(i => i.Direction == InvoiceDirection.AR && i.Status != InvoiceStatus.Cancelled)
            .Where(i => i.IssueDate > Today.AddMonths(-12))
            .GroupBy(i => i.CounterpartyId)
            .Select(g => g.Sum(ApproxPln))
            .OrderDescending()
            .ToList();

        var topShare = revenue[0] / revenue.Sum();
        Assert.InRange(topShare, 0.35m, 0.45m);
        Assert.True(revenue[1] / revenue.Sum() < 0.10m, "only one customer should dominate");
    }

    [Fact]
    public void Some_receivables_are_overdue_including_long_overdue_ones()
    {
        var overdue = Data.Invoices
            .Where(i => i.Direction == InvoiceDirection.AR && i.Status == InvoiceStatus.Open && i.DueDate < Today)
            .ToList();

        Assert.NotEmpty(overdue);
        Assert.Contains(overdue, i => Today.DayNumber - i.DueDate.DayNumber > 60);
    }

    [Fact]
    public void Every_invoice_satisfies_the_database_invariants()
    {
        Assert.All(Data.Invoices, i =>
        {
            Assert.True(i.AmountMinor > 0);
            Assert.True(i.DueDate >= i.IssueDate);
            Assert.Equal(i.Status == InvoiceStatus.Paid, i.PaidDate is not null);
            if (i.PaidDate is { } paid)
            {
                Assert.InRange(paid, i.IssueDate, Today);
            }

            Assert.Equal(Tenants.Demo, i.TenantId);
        });
    }

    [Fact]
    public void Invoice_numbers_are_unique_per_counterparty_and_names_are_unique()
    {
        Assert.Equal(
            Data.Invoices.Count,
            Data.Invoices.Select(i => (i.CounterpartyId, i.Number)).Distinct().Count());
        Assert.Equal(Data.Counterparties.Count, Data.Counterparties.Select(c => c.Name).Distinct().Count());
        Assert.All(Data.Invoices, i => Assert.Contains(Data.Counterparties, c => c.Id == i.CounterpartyId));
    }

    [Fact]
    public void Company_has_bank_balances_today_and_recurring_outflows()
    {
        Assert.All(Data.BankBalances, b => Assert.Equal(Today, b.AsOf));
        Assert.Equal(3, Data.BankBalances.Select(b => b.Currency).Distinct().Count());
        Assert.Contains(Data.RecurringOutflows, o => o.Name == "Payroll" && o.DayOfMonth == 10);
        Assert.Contains(Data.RecurringOutflows, o => o.Name == "Office rent" && o.DayOfMonth == 1);
        Assert.All(Data.RecurringOutflows, o => Assert.InRange(o.DayOfMonth, 1, 28));
    }
}
