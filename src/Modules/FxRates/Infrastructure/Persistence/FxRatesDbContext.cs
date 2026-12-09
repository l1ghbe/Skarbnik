using Microsoft.EntityFrameworkCore;
using Skarbnik.FxRates.Domain;

namespace Skarbnik.FxRates.Infrastructure.Persistence;

/// <summary>EF Core context of the FxRates module; owns the <c>fx</c> schema (ADR-001).</summary>
public sealed class FxRatesDbContext(DbContextOptions<FxRatesDbContext> options) : DbContext(options)
{
    public const string Schema = "fx";

    public DbSet<FxRate> Rates => Set<FxRate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<FxRate>(b =>
        {
            b.ToTable("fx_rates", t =>
            {
                t.HasCheckConstraint("ck_fx_rates_currency", "currency IN ('EUR', 'USD')");
                t.HasCheckConstraint("ck_fx_rates_mid_rate_positive", "mid_rate > 0");
            });
            // One NBP table per business day, so (currency, date) identifies a rate; makes ingestion idempotent.
            b.HasKey(e => new { e.Currency, e.EffectiveDate });
            b.Property(e => e.Currency).HasMaxLength(3);
            b.Property(e => e.MidRate).HasPrecision(12, 6);
            b.Property(e => e.TableNo).HasMaxLength(32);
        });
    }

    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}
