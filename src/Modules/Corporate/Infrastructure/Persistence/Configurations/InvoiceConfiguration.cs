using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Number).HasMaxLength(64);
        builder.Property(e => e.Direction).HasConversion<string>().HasMaxLength(2);
        builder.Property(e => e.Currency).HasConversion<string>().HasMaxLength(3);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);

        builder.HasOne<Counterparty>()
            .WithMany()
            .HasForeignKey(e => e.CounterpartyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Import is idempotent by invoice number + counterparty (SPEC F6).
        builder.HasIndex(e => new { e.TenantId, e.CounterpartyId, e.Number }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.Status, e.DueDate });

        // The database guards the same invariants as the domain (SPEC §5.3, §6.1).
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_invoices_amount_positive", "amount_minor > 0");
            t.HasCheckConstraint("ck_invoices_due_after_issue", "due_date >= issue_date");
            t.HasCheckConstraint("ck_invoices_currency", "currency IN ('PLN', 'EUR', 'USD')");
            t.HasCheckConstraint(
                "ck_invoices_paid_date_matches_status",
                "(status = 'Paid') = (paid_date IS NOT NULL)");
        });
    }
}
