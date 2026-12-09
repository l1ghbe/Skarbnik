using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.DemoData;
using Skarbnik.Corporate.Domain;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Xunit;

namespace Skarbnik.Corporate.Tests;

/// <summary>SPEC F9 demo generator: every simulated event leaves invoices and cash consistent.</summary>
public sealed class LiveDemoStepTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly string _database = Guid.NewGuid().ToString();

    public LiveDemoStepTests()
    {
        using var db = Context();
        var data = DemoDataGenerator.Generate(Today, Tenants.Demo);
        db.Counterparties.AddRange(data.Counterparties);
        db.Invoices.AddRange(data.Invoices);
        db.BankBalances.AddRange(data.BankBalances);
        db.SaveChanges();
    }

    private CorporateDbContext Context() =>
        new(new DbContextOptionsBuilder<CorporateDbContext>().UseInMemoryDatabase(_database).Options, new FixedTenantContext(Tenants.Demo));

    private async Task<InvoicesChanged?> Step(LiveDemoStep.Action action, int seed = 1, DateOnly? today = null, int max = 5_000)
    {
        await using var db = Context();
        var step = new LiveDemoStep(db, new FixedTenantContext(Tenants.Demo), new Clock(today ?? Today), TimeProvider.System,
            Options.Create(new DemoGeneratorOptions { MaxGeneratedInvoices = max }));
        return await step.RunAsync(action, new Random(seed), TestContext.Current.CancellationToken);
    }

    private Dictionary<Currency, long> Cash(DateOnly today)
    {
        using var db = Context();
        return db.BankBalances.AsNoTracking().Where(b => b.AsOf <= today).AsEnumerable()
            .GroupBy(b => b.AccountId).Select(g => g.MaxBy(b => b.AsOf)!)
            .GroupBy(b => b.Currency).ToDictionary(g => g.Key, g => g.Sum(b => b.BalanceMinor));
    }

    private Invoice Invoice(Guid id)
    {
        using var db = Context();
        return db.Invoices.AsNoTracking().Single(i => i.Id == id);
    }

    [Fact]
    public async Task A_customer_payment_closes_the_invoice_and_grows_cash()
    {
        var before = Cash(Today);

        var change = await Step(LiveDemoStep.Action.CustomerPays);

        var paid = Invoice(Assert.Single(change!.Updated));
        Assert.Empty(change.Added);
        Assert.Equal((InvoiceDirection.AR, InvoiceStatus.Paid, (DateOnly?)Today), (paid.Direction, paid.Status, paid.PaidDate));
        Assert.Equal(before[paid.Currency] + paid.AmountMinor, Cash(Today)[paid.Currency]);
        Assert.Equal(InvoicesChanged.DemoGeneratorSource, change.Source);
        Assert.Contains(paid.Number, change.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Paying_a_supplier_closes_the_payable_and_shrinks_cash()
    {
        var before = Cash(Today);

        var change = await Step(LiveDemoStep.Action.WePaySupplier);

        var paid = Invoice(Assert.Single(change!.Updated));
        Assert.Equal((InvoiceDirection.AP, InvoiceStatus.Paid), (paid.Direction, paid.Status));
        Assert.Equal(before[paid.Currency] - paid.AmountMinor, Cash(Today)[paid.Currency]);
    }

    [Fact]
    public async Task A_new_invoice_is_open_numbered_live_and_leaves_cash_alone()
    {
        var before = Cash(Today);

        var change = await Step(LiveDemoStep.Action.NewInvoice);

        var issued = Invoice(Assert.Single(change!.Added));
        Assert.StartsWith(LiveDemoStep.LivePrefix, issued.Number, StringComparison.Ordinal);
        Assert.Equal((InvoiceStatus.Open, Today), (issued.Status, issued.IssueDate));
        Assert.True(issued.DueDate > Today);
        Assert.Equal(before, Cash(Today));
    }

    [Fact]
    public async Task At_the_cap_it_stops_creating_invoices()
    {
        var change = await Step(LiveDemoStep.Action.NewInvoice, max: 0);

        Assert.Empty(change!.Added);
        Assert.Single(change.Updated);
    }

    [Fact]
    public async Task On_a_new_day_the_balance_moves_on_a_new_row_for_that_day()
    {
        var tomorrow = Today.AddDays(1);
        var before = Cash(tomorrow);

        var change = await Step(LiveDemoStep.Action.CustomerPays, today: tomorrow);

        var paid = Invoice(change!.Updated[0]);
        Assert.Equal(before[paid.Currency] + paid.AmountMinor, Cash(tomorrow)[paid.Currency]);
        Assert.Equal(before[paid.Currency], Cash(Today)[paid.Currency]); // yesterday's balance is history
    }

    [Fact]
    public async Task Many_random_steps_keep_cash_equal_to_the_payments()
    {
        var before = Cash(Today);
        var random = new Random(42);
        for (var i = 0; i < 60; i++)
        {
            await Step(LiveDemoStep.Pick(random), seed: i);
        }

        await using var db = Context();
        var paidToday = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Paid && i.PaidDate == Today).ToList();
        var after = Cash(Today);
        foreach (var currency in before.Keys)
        {
            var net = paidToday.Where(i => i.Currency == currency)
                .Sum(i => i.Direction == InvoiceDirection.AR ? i.AmountMinor : -i.AmountMinor);
            var seededToday = DemoDataGenerator.Generate(Today, Tenants.Demo).Invoices
                .Where(i => i.Currency == currency && i.Status == InvoiceStatus.Paid && i.PaidDate == Today)
                .Sum(i => i.Direction == InvoiceDirection.AR ? i.AmountMinor : -i.AmountMinor);
            Assert.Equal(before[currency] + net - seededToday, after[currency]);
        }

        Assert.DoesNotContain(db.Invoices.AsNoTracking().ToList(), i => i.PaidDate < i.IssueDate);
    }

    private sealed class Clock(DateOnly today) : IBusinessClock
    {
        public DateOnly Today { get; } = today;
    }
}
