// Skarbnik migrator: a one-off job that runs before the API (AGENTS.md §5, SPEC §16 step 1.1).
// It connects as the database owner, applies EF Core migrations, grants the app role data access,
// and prints row counts. Demo data seeding is added in step 1.1b.
using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Skarbnik.Migrator;

const string ConnectionVariable = "ConnectionStrings__Migrator";

var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
if (string.IsNullOrWhiteSpace(connectionString))
{
    await Console.Error.WriteLineAsync($"{ConnectionVariable} is not set.");
    return 1;
}

using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
var ct = cts.Token;

var options = new DbContextOptionsBuilder<CorporateDbContext>();
CorporateDbContext.Configure(options, connectionString);
await using var corporate = new CorporateDbContext(options.Options, new FixedTenantContext(Tenants.Demo));

var pending = (await corporate.Database.GetPendingMigrationsAsync(ct)).ToList();
Console.WriteLine($"corporate: {pending.Count} pending migration(s)");
await corporate.Database.MigrateAsync(ct);

await DatabaseGrants.GrantDataAccessAsync(corporate, CorporateDbContext.Schema, ct);
Console.WriteLine($"corporate: data access granted to {DatabaseGrants.AppRole}");

Console.WriteLine(
    $"corporate rows: counterparties={await corporate.Counterparties.CountAsync(ct)}, " +
    $"invoices={await corporate.Invoices.CountAsync(ct)}, " +
    $"bank_balances={await corporate.BankBalances.CountAsync(ct)}, " +
    $"recurring_outflows={await corporate.RecurringOutflows.CountAsync(ct)}");

return 0;
