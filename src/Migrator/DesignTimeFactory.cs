using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Infrastructure.Persistence;

namespace Skarbnik.Migrator;

/// <summary>
/// Used only by `dotnet ef migrations add`. Creating a migration never connects to a database,
/// so the connection string is a placeholder without credentials.
/// </summary>
internal sealed class CorporateDesignTimeFactory : IDesignTimeDbContextFactory<CorporateDbContext>
{
    public CorporateDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CorporateDbContext>();
        CorporateDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new CorporateDbContext(options.Options, new FixedTenantContext(Tenants.Demo));
    }
}
