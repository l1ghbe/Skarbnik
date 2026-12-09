// Skarbnik migrator: a one-off job that runs before the API (AGENTS.md §5, SPEC §16 step 1.1).
// It connects as the database owner, applies EF Core migrations of every module, grants the app role
// data access, loads fallback FX rates if none exist, creates roles and accounts (step 2.1), adds the demo
// limit rules (step 2.2), re-seeds the demo data when Seed__DemoData=true (SPEC F9), and prints row counts.
using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Skarbnik.FxRates.Infrastructure.Persistence;
using Skarbnik.Identity.Infrastructure.Persistence;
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

var fxOptions = new DbContextOptionsBuilder<FxRatesDbContext>();
FxRatesDbContext.Configure(fxOptions, connectionString);
await using var fx = new FxRatesDbContext(fxOptions.Options);

Console.WriteLine($"fx: {(await fx.Database.GetPendingMigrationsAsync(ct)).Count()} pending migration(s)");
await fx.Database.MigrateAsync(ct);
await DatabaseGrants.GrantDataAccessAsync(fx, FxRatesDbContext.Schema, ct);
var seededRates = await FxRatesSnapshotSeeder.SeedIfEmptyAsync(fx, FxRatesSnapshotSeeder.DefaultPath, DateTimeOffset.UtcNow, ct);
Console.WriteLine(
    $"fx: {seededRates} fallback rate(s) loaded; rows={await fx.Rates.CountAsync(ct)}, " +
    $"newest table={await fx.Rates.MaxAsync(r => (DateOnly?)r.EffectiveDate, ct):yyyy-MM-dd}");

var identityOptions = new DbContextOptionsBuilder<SkarbnikIdentityDbContext>();
SkarbnikIdentityDbContext.Configure(identityOptions, connectionString);
await using (var identity = new SkarbnikIdentityDbContext(identityOptions.Options))
{
    Console.WriteLine($"identity: {(await identity.Database.GetPendingMigrationsAsync(ct)).Count()} pending migration(s)");
    await identity.Database.MigrateAsync(ct);
    await DatabaseGrants.GrantDataAccessAsync(identity, SkarbnikIdentityDbContext.Schema, ct);
}

var coreOptions = new DbContextOptionsBuilder<CoreDbContext>();
CoreDbContext.Configure(coreOptions, connectionString);
await using (var core = new CoreDbContext(coreOptions.Options, new FixedTenantContext(Tenants.Demo)))
{
    Console.WriteLine($"core: {(await core.Database.GetPendingMigrationsAsync(ct)).Count()} pending migration(s)");
    await core.Database.MigrateAsync(ct);
    await DatabaseGrants.GrantDataAccessAsync(core, CoreDbContext.Schema, ct);
    await DatabaseGrants.MakeAppendOnlyAsync(core, CoreDbContext.Schema, CoreDbContext.AuditTable, ct);
    Console.WriteLine($"core: {await LimitRulesSeeder.SeedAsync(core, ct)} limit rule(s) added; audit log is append-only for {DatabaseGrants.AppRole}");
}

foreach (var account in await IdentitySeeder.SeedAsync(connectionString, ct))
{
    Console.WriteLine($"identity: account {account}");
}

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
