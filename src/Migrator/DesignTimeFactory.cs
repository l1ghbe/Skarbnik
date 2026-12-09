using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.Infrastructure.Persistence;
using Skarbnik.FxRates.Infrastructure.Persistence;
using Skarbnik.Identity.Infrastructure.Persistence;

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

/// <summary>Design-time factory for the FxRates module's migrations.</summary>
internal sealed class FxRatesDesignTimeFactory : IDesignTimeDbContextFactory<FxRatesDbContext>
{
    public FxRatesDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FxRatesDbContext>();
        FxRatesDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new FxRatesDbContext(options.Options);
    }
}

/// <summary>Design-time factory for the Identity module's migrations.</summary>
internal sealed class IdentityDesignTimeFactory : IDesignTimeDbContextFactory<SkarbnikIdentityDbContext>
{
    public SkarbnikIdentityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SkarbnikIdentityDbContext>();
        SkarbnikIdentityDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new SkarbnikIdentityDbContext(options.Options);
    }
}

/// <summary>Design-time factory for the Core module's migrations (limits, alerts, audit).</summary>
internal sealed class CoreDesignTimeFactory : IDesignTimeDbContextFactory<CoreDbContext>
{
    public CoreDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CoreDbContext>();
        CoreDbContext.Configure(options, "Host=localhost;Database=skarbnik");
        return new CoreDbContext(options.Options, new FixedTenantContext(Tenants.Demo));
    }
}
