using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Skarbnik.Core.Fx;
using Skarbnik.FxRates.Application;
using Skarbnik.FxRates.Infrastructure.Nbp;
using Skarbnik.FxRates.Infrastructure.Persistence;

namespace Skarbnik.FxRates;

/// <summary>
/// FxRates module: NBP rate ingestion. Runs as a hosted worker inside the API in the MVP;
/// the rest of the system sees it only through its public types, so it can move to its own service (ADR-001).
/// </summary>
public static class FxRatesModule
{
    public static IServiceCollection AddFxRatesModule(
        this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        var section = configuration.GetSection(FxRatesOptions.Section);
        services.Configure<FxRatesOptions>(section);

        services.AddDbContext<FxRatesDbContext>(o => FxRatesDbContext.Configure(o, connectionString));
        services.AddScoped<FxRatesSync>();
        services.AddScoped<IFxRateTableProvider, DbFxRateTableProvider>();

        services.AddHttpClient<IFxRateSource, NbpFxRateSource>(client =>
            {
                client.BaseAddress = NbpFxRateSource.BaseAddress;
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            })
            // Retries with backoff, per-attempt and total timeouts, circuit breaker.
            .AddStandardResilienceHandler();

        if (section.GetValue(nameof(FxRatesOptions.WorkerEnabled), defaultValue: true))
        {
            services.AddHostedService<FxRatesWorker>();
        }

        return services;
    }

    public static IHealthChecksBuilder AddFxFreshnessCheck(this IHealthChecksBuilder builder, params string[] tags) =>
        builder.AddCheck<FxFreshnessHealthCheck>("fx-freshness", HealthStatus.Degraded, tags, TimeSpan.FromSeconds(3));
}
