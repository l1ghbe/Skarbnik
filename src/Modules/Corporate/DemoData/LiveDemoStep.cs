using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Money;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Domain;
using Skarbnik.Corporate.Infrastructure.Persistence;

namespace Skarbnik.Corporate.DemoData;

/// <summary>
/// One simulated business event for the current tenant, written to the real tables in one transaction, so the
/// dashboard, the grid and the limits all stay consistent (SPEC F9):
/// - a customer pays an open receivable — the invoice is paid and the account in its currency grows;
/// - we pay an open payable — the invoice is paid and the account shrinks;
/// - a new invoice is issued to an existing counterparty, in the currency they use.
/// Generated invoices are numbered <c>LIVE/…</c>, so they are recognisable and countable.
/// </summary>
public sealed class LiveDemoStep(
    CorporateDbContext db, ITenantContext tenant, IBusinessClock clock, TimeProvider time, IOptions<DemoGeneratorOptions> options)
{
    public const string LivePrefix = "LIVE/";

    public enum Action
    {
        CustomerPays,
        WePaySupplier,
        NewInvoice,
    }

    public static Action Pick(Random random) => random.Next(100) switch
    {
        < 40 => Action.CustomerPays,
        < 65 => Action.WePaySupplier,
        _ => Action.NewInvoice,
    };

    public async Task<InvoicesChanged?> RunAsync(Action action, Random random, CancellationToken ct)
    {
        var today = clock.Today;
        if (action == Action.NewInvoice
            && await db.Invoices.CountAsync(i => i.Number.StartsWith(LivePrefix), ct) >= options.Value.MaxGeneratedInvoices)
        {
            action = Action.CustomerPays; // cap reached: keep settling, stop growing
        }

        var change = action switch
        {
            Action.CustomerPays => await PayAsync(InvoiceDirection.AR, random, today, ct),
            Action.WePaySupplier => await PayAsync(InvoiceDirection.AP, random, today, ct),
            _ => await IssueAsync(random, today, ct),
        };
        if (change is null)
        {
            return null;
        }

        await db.SaveChangesAsync(ct);
        return change;
    }

    /// <summary>Settles one open invoice due within the next 30 days or already overdue — what would really get paid.</summary>
    private async Task<InvoicesChanged?> PayAsync(InvoiceDirection direction, Random random, DateOnly today, CancellationToken ct)
    {
        var horizon = today.AddDays(30);
        var candidates = await db.Invoices
            .Where(i => i.Status == InvoiceStatus.Open && i.Direction == direction && i.DueDate <= horizon && i.IssueDate <= today)
            .OrderBy(i => i.Id)
            .ToListAsync(ct);
        if (candidates.Count == 0)
        {
            return null;
        }

        var invoice = candidates[random.Next(candidates.Count)];
        invoice.MarkPaid(today);
        var account = await TodaysBalanceAsync(invoice.Currency, today, ct);
        if (account is null)
        {
            return null; // no account in that currency: nothing sensible to simulate
        }

        account.Post(direction == InvoiceDirection.AR ? invoice.AmountMinor : -invoice.AmountMinor);
        var who = await NameAsync(invoice.CounterpartyId, ct);
        var what = direction == InvoiceDirection.AR ? $"Payment received from {who}" : $"Paid supplier {who}";
        return Changed([], [invoice.Id], $"{what}: {invoice.Number}, {Amount(invoice)}");
    }

    private async Task<InvoicesChanged?> IssueAsync(Random random, DateOnly today, CancellationToken ct)
    {
        var direction = random.Next(100) < 60 ? InvoiceDirection.AR : InvoiceDirection.AP;
        // A recent invoice of that direction as the template: real counterparty, its currency, a similar amount.
        var recent = await db.Invoices
            .Where(i => i.Direction == direction && i.Status != InvoiceStatus.Cancelled && i.IssueDate > today.AddMonths(-6))
            .OrderBy(i => i.Id)
            .ToListAsync(ct);
        if (recent.Count == 0)
        {
            return null;
        }

        var template = recent[random.Next(recent.Count)];
        var amount = Math.Max(100, MinorUnits.Round(template.AmountMinor * (0.8m + (decimal)random.NextDouble() * 0.4m)));
        var invoice = new Invoice
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenant.TenantId,
            CounterpartyId = template.CounterpartyId,
            Number = $"{LivePrefix}{today:yyyy/MM/dd}/{Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture)[^8..]}",
            Direction = direction,
            Currency = template.Currency,
            AmountMinor = amount,
            IssueDate = today,
            DueDate = today.AddDays(direction == InvoiceDirection.AR ? 30 : 21),
            Status = InvoiceStatus.Open,
        };
        db.Invoices.Add(invoice);
        var who = await NameAsync(invoice.CounterpartyId, ct);
        var what = direction == InvoiceDirection.AR ? $"Invoice issued to {who}" : $"Invoice received from {who}";
        return Changed([invoice.Id], [], $"{what}: {Amount(invoice)}");
    }

    /// <summary>
    /// The account's balance row for today; if the newest one is older, today's row starts from it
    /// (one row per account and day — the unique index on the table).
    /// </summary>
    private async Task<BankBalance?> TodaysBalanceAsync(Currency currency, DateOnly today, CancellationToken ct)
    {
        var newest = await db.BankBalances
            .Where(b => b.Currency == currency && b.AsOf <= today)
            .OrderByDescending(b => b.AsOf)
            .ThenBy(b => b.AccountId)
            .FirstOrDefaultAsync(ct);
        if (newest is null || newest.AsOf == today)
        {
            return newest;
        }

        var todays = new BankBalance
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenant.TenantId,
            AccountId = newest.AccountId,
            Currency = currency,
            BalanceMinor = newest.BalanceMinor,
            AsOf = today,
        };
        db.BankBalances.Add(todays);
        return todays;
    }

    private async Task<string> NameAsync(Guid counterpartyId, CancellationToken ct) =>
        await db.Counterparties.Where(c => c.Id == counterpartyId).Select(c => c.Name).SingleOrDefaultAsync(ct) ?? "?";

    private static string Amount(Invoice i) => $"{MinorUnits.Format(i.AmountMinor)} {i.Currency}";

    private InvoicesChanged Changed(IReadOnlyList<Guid> added, IReadOnlyList<Guid> updated, string description) =>
        new(tenant.TenantId, added, updated, InvoicesChanged.DemoGeneratorSource, description, time.GetUtcNow());
}
