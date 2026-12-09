using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Skarbnik.FxRates.Infrastructure.Persistence;
using Xunit;

namespace Skarbnik.FxRates.Tests;

public sealed class FxRatesModelTests
{
    private static FxRatesDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<FxRatesDbContext>();
        FxRatesDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new FxRatesDbContext(options.Options);
    }

    [Fact]
    public void Rates_live_in_the_fx_schema_as_decimals_without_tenant()
    {
        using var context = CreateContext();
        var entity = Assert.Single(context.Model.GetEntityTypes());

        Assert.Equal(FxRatesDbContext.Schema, entity.GetSchema());
        Assert.Equal(typeof(decimal), entity.FindProperty("MidRate")!.ClrType);
        // Documented exception to AGENTS.md §2: shared public reference data has no tenant.
        Assert.Null(entity.FindProperty("TenantId"));
        Assert.DoesNotContain(entity.GetProperties(), p => p.ClrType == typeof(double) || p.ClrType == typeof(float));
    }

    [Fact]
    public void Migrations_are_up_to_date_with_the_model()
    {
        using var context = CreateContext();
        Assert.False(context.Database.HasPendingModelChanges(), "Run `dotnet ef migrations add` for FxRatesDbContext.");
    }

    [Fact]
    public void Fallback_snapshot_is_real_NBP_data_covering_the_demo_period()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "nbp-table-a-eur-usd.json")));
        var rates = doc.RootElement.GetProperty("rates").EnumerateArray().ToList();

        Assert.InRange(rates.Count, 800, 900);
        Assert.All(rates, r => Assert.Contains(r.GetProperty("currency").GetString(), new[] { "EUR", "USD" }));
        Assert.All(rates, r => Assert.InRange(r.GetProperty("mid").GetDecimal(), 3m, 6m));
        var dates = rates.Select(r => DateOnly.Parse(r.GetProperty("date").GetString()!, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.True(dates.Min() <= new DateOnly(2025, 6, 1), "snapshot must start before the 18-month demo history");
    }
}
