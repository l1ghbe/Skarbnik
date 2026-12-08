// Skarbnik migrator: a one-off job that runs before the API (AGENTS.md §5, SPEC §16 step 1.1).
// It connects as the database owner, applies EF Core migrations, grants the app role data access,
// re-seeds the demo data when Seed__DemoData=true (SPEC F9), and prints row counts.
using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Skarbnik.Migrator;

const string ConnectionVariable = "ConnectionStrings__Migrator";
const string SeedVariable = "Seed__DemoData";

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

if (string.Equals(Environment.GetEnvironmentVariable(SeedVariable), "true", StringComparison.OrdinalIgnoreCase))
{
    var today = new WarsawBusinessClock(TimeProvider.System).Today;
    await DemoSeeder.SeedAsync(corporate, today, ct);
    Console.WriteLine($"corporate: demo data re-seeded for business date {today:yyyy-MM-dd}");
}

Console.WriteLine(
    $"corporate rows: counterparties={await corporate.Counterparties.CountAsync(ct)}, " +
    $"invoices={await corporate.Invoices.CountAsync(ct)}, " +
    $"bank_balances={await corporate.BankBalances.CountAsync(ct)}, " +
    $"recurring_outflows={await corporate.RecurringOutflows.CountAsync(ct)}");

return 0;
