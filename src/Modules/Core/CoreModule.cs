using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Api;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core;

/// <summary>
/// Core module: limits, alerts, scenarios, audit.
/// Core is domain-agnostic and must stay reusable by the future fund product (AGENTS.md §2): the numbers it
/// watches come from an <see cref="ILimitMetricSource"/> that a business module registers.
/// </summary>
public static class CoreModule
{
    public static IServiceCollection AddCoreModule(
        this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        var section = configuration.GetSection(LimitsOptions.Section);
        services.Configure<LimitsOptions>(section);
        services.AddDbContext<CoreDbContext>(o => CoreDbContext.Configure(o, connectionString));
        services.AddScoped<TenantOverride>();
        services.AddScoped<IEventPublisher, ScopedEventPublisher>();
        services.AddScoped<LimitEngine>();
        services.AddScoped<LimitPreview>();
        services.AddSingleton<LimitEvaluationSignal>();
        services.AddSingleton<ILimitEvaluationTrigger>(sp => sp.GetRequiredService<LimitEvaluationSignal>());

        if (section.GetValue(nameof(LimitsOptions.WorkerEnabled), defaultValue: true))
        {
            services.AddHostedService<LimitsWorker>();
        }

        return services;
    }
}
