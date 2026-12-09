using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Infrastructure.Persistence;

namespace Skarbnik.Corporate;

/// <summary>Corporate module: invoices, cash, FX exposure (SPEC §5.2). Endpoints: <see cref="Api.CorporateEndpoints"/>.</summary>
public static class CorporateModule
{
    public static IServiceCollection AddCorporateModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<CorporateDbContext>(o => CorporateDbContext.Configure(o, connectionString));
        services.AddScoped<ICorporateReadModel, DbCorporateReadModel>();
        services.AddScoped<ILimitMetricSource, CorporateLimitMetrics>();
        return services;
    }
}
