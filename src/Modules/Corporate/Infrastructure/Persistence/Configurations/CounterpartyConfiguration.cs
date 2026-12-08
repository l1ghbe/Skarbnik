using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Skarbnik.Corporate.Domain;

namespace Skarbnik.Corporate.Infrastructure.Persistence.Configurations;

internal sealed class CounterpartyConfiguration : IEntityTypeConfiguration<Counterparty>
{
    public void Configure(EntityTypeBuilder<Counterparty> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).HasMaxLength(200);
        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();
    }
}
