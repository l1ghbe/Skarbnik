using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Audit;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Infrastructure;

/// <summary>EF Core context of the Core module: limits, alerts and the audit log in the <c>core</c> schema.</summary>
public sealed class CoreDbContext(DbContextOptions<CoreDbContext> options, ITenantContext tenant) : DbContext(options)
{
    public const string Schema = "core";
    public const string AuditTable = "audit_events";

    private Guid CurrentTenantId => tenant.TenantId;

    public DbSet<LimitRule> LimitRules => Set<LimitRule>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<LimitRule>(b =>
        {
            b.HasKey(r => r.Id);
            b.Property(r => r.Type).HasConversion<string>().HasMaxLength(40);
            b.Property(r => r.Name).HasMaxLength(100);
            b.Property(r => r.Version).IsRowVersion();
            b.Ignore(r => r.Unit);
            b.Ignore(r => r.Direction);
            b.HasIndex(r => new { r.TenantId, r.Type });
            b.HasQueryFilter(r => r.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<Alert>(b =>
        {
            b.HasKey(a => a.Id);
            b.Property(a => a.Severity).HasConversion<string>().HasMaxLength(20);
            b.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            b.Property(a => a.ScopeKey).HasMaxLength(100);
            b.Property(a => a.ScopeLabel).HasMaxLength(200);
            b.Property(a => a.AcknowledgementComment).HasMaxLength(Alert.MaxCommentLength);
            b.Property(a => a.Version).IsRowVersion();
            b.Ignore(a => a.IsActive);
            b.Ignore(a => a.State);
            b.HasOne<LimitRule>().WithMany().HasForeignKey(a => a.RuleId).OnDelete(DeleteBehavior.Restrict);
            // SPEC F4 dedupe, enforced by the database too: one active alert per (rule, scope).
            b.HasIndex(a => new { a.TenantId, a.RuleId, a.ScopeKey })
                .IsUnique()
                .HasFilter("status <> 'Resolved'")
                .HasDatabaseName("ux_alerts_one_active_per_scope");
            b.HasIndex(a => new { a.TenantId, a.Status });
            b.HasQueryFilter(a => a.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<AuditEvent>(b =>
        {
            b.ToTable(AuditTable);
            b.HasKey(e => e.Id);
            b.Property(e => e.Action).HasMaxLength(60);
            b.Property(e => e.EntityType).HasMaxLength(60);
            b.Property(e => e.EntityId).HasMaxLength(100);
            b.Property(e => e.CorrelationId).HasMaxLength(100);
            b.Property(e => e.Before).HasColumnType("jsonb");
            b.Property(e => e.After).HasColumnType("jsonb");
            b.HasIndex(e => new { e.TenantId, e.OccurredAt });
            b.HasIndex(e => new { e.TenantId, e.EntityType, e.EntityId });
            b.HasQueryFilter(e => e.TenantId == CurrentTenantId);
        });
    }

    /// <summary>Npgsql options shared by the API, the migrator and design-time tooling.</summary>
    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}
