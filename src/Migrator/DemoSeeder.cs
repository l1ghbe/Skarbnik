using Microsoft.EntityFrameworkCore;
using Skarbnik.Corporate.DemoData;
using Skarbnik.Corporate.Infrastructure.Persistence;

namespace Skarbnik.Migrator;

/// <summary>
/// Replaces the demo tenant's Corporate data with a freshly generated data set (SPEC F9:
/// "demo data is re-seeded on application start"). Runs in one transaction: either the whole
/// new data set is visible or the old one stays.
/// </summary>
internal static class DemoSeeder
{
    public static async Task SeedAsync(CorporateDbContext context, DateOnly today, CancellationToken ct)
    {
        var data = DemoDataGenerator.Generate(today, Skarbnik.Core.Tenancy.Tenants.Demo);

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        // Query filters limit each delete to the current (demo) tenant. Children before parents.
        await context.Invoices.ExecuteDeleteAsync(ct);
        await context.Counterparties.ExecuteDeleteAsync(ct);
        await context.BankBalances.ExecuteDeleteAsync(ct);
        await context.RecurringOutflows.ExecuteDeleteAsync(ct);

        context.Counterparties.AddRange(data.Counterparties);
        context.Invoices.AddRange(data.Invoices);
        context.BankBalances.AddRange(data.BankBalances);
        context.RecurringOutflows.AddRange(data.RecurringOutflows);
        await context.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        context.ChangeTracker.Clear();
    }
}
