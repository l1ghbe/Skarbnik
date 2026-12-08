using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Xunit;

namespace Skarbnik.Corporate.Tests;

/// <summary>
/// Checks the EF Core model without a database: the rules in AGENTS.md §1–2 and SPEC §5.3
/// that must hold for every entity, including ones added later.
/// </summary>
public sealed class CorporateModelTests
{
    private static CorporateDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CorporateDbContext>();
        CorporateDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new CorporateDbContext(options.Options, new FixedTenantContext(Tenants.Demo));
    }

    private static IEnumerable<IEntityType> EntityTypes(CorporateDbContext context) =>
        context.Model.GetEntityTypes().Where(e => !e.IsOwned());

    [Fact]
    public void Every_entity_is_tenant_scoped_and_filtered_by_tenant()
    {
        using var context = CreateContext();

        foreach (var entity in EntityTypes(context))
        {
            Assert.True(
                typeof(ITenantScoped).IsAssignableFrom(entity.ClrType),
                $"{entity.ClrType.Name} must implement ITenantScoped");
            Assert.NotEmpty(entity.GetDeclaredQueryFilters());
        }
    }

    [Fact]
    public void Every_table_lives_in_the_corporate_schema()
    {
        using var context = CreateContext();

        foreach (var entity in EntityTypes(context))
        {
            Assert.Equal(CorporateDbContext.Schema, entity.GetSchema());
        }
    }

    [Fact]
    public void No_column_uses_floating_point()
    {
        using var context = CreateContext();
        Type[] forbidden = [typeof(float), typeof(double), typeof(float?), typeof(double?)];

        var offenders = EntityTypes(context)
            .SelectMany(e => e.GetProperties())
            .Where(p => forbidden.Contains(p.ClrType))
            .Select(p => $"{p.DeclaringType.ClrType.Name}.{p.Name}")
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Money_columns_are_integer_minor_units()
    {
        using var context = CreateContext();

        var moneyProperties = EntityTypes(context)
            .SelectMany(e => e.GetProperties())
            .Where(p => p.Name.EndsWith("Minor", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(moneyProperties);
        Assert.All(moneyProperties, p => Assert.Equal(typeof(long), p.ClrType));
    }

    [Fact]
    public void Migrations_are_up_to_date_with_the_model()
    {
        using var context = CreateContext();

        Assert.False(
            context.Database.HasPendingModelChanges(),
            "The model changed without a migration. Run `dotnet ef migrations add` (see docs/journal.md, step 1.1).");
    }
}
