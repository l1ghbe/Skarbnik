using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Infrastructure.Persistence;

/// <summary>
/// EF Core context of the Corporate module. It owns the <c>corporate</c> schema and nothing else (ADR-001).
/// Every entity is filtered by the current tenant.
/// </summary>
public sealed class CorporateDbContext(DbContextOptions<CorporateDbContext> options, ITenantContext tenant)
    : DbContext(options)
{
    public const string Schema = "corporate";

    // Read through a property so EF parameterises the filter per context instance.
    private Guid CurrentTenantId => tenant.TenantId;

    public DbSet<Counterparty> Counterparties => Set<Counterparty>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<BankBalance> BankBalances => Set<BankBalance>();
    public DbSet<RecurringOutflow> RecurringOutflows => Set<RecurringOutflow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CorporateDbContext).Assembly);

        modelBuilder.Entity<Counterparty>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        modelBuilder.Entity<Invoice>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        modelBuilder.Entity<BankBalance>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        modelBuilder.Entity<RecurringOutflow>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
    }

    /// <summary>Npgsql options shared by the API, the migrator and design-time tooling.</summary>
    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}
