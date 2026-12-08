using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Infrastructure.Persistence.Configurations;

internal sealed class RecurringOutflowConfiguration : IEntityTypeConfiguration<RecurringOutflow>
{
    public void Configure(EntityTypeBuilder<RecurringOutflow> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).HasMaxLength(200);
        builder.Property(e => e.Currency).HasConversion<string>().HasMaxLength(3);
        builder.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_recurring_outflows_amount_positive", "amount_minor > 0");
            t.HasCheckConstraint("ck_recurring_outflows_day", "day_of_month BETWEEN 1 AND 28");
            t.HasCheckConstraint("ck_recurring_outflows_currency", "currency IN ('PLN', 'EUR', 'USD')");
        });
    }
}
