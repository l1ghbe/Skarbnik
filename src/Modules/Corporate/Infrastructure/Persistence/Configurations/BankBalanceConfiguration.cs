using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Infrastructure.Persistence.Configurations;

internal sealed class BankBalanceConfiguration : IEntityTypeConfiguration<BankBalance>
{
    public void Configure(EntityTypeBuilder<BankBalance> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.AccountId).HasMaxLength(64);
        builder.Property(e => e.Currency).HasConversion<string>().HasMaxLength(3);
        builder.HasIndex(e => new { e.TenantId, e.AccountId, e.AsOf }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_bank_balances_currency", "currency IN ('PLN', 'EUR', 'USD')"));
    }
}
