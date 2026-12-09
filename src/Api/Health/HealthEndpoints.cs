using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using Skarbnik.FxRates;
using StackExchange.Redis;

namespace Skarbnik.Api.Health;

/// <summary>
/// Health endpoints (SPEC §13):
/// <c>/health/live</c> — the process is up (no dependencies checked);
/// <c>/health/ready</c> — PostgreSQL and Redis are reachable (Unhealthy otherwise) and FX rates are
/// fresh (Degraded otherwise, still HTTP 200).
/// </summary>
internal static class HealthEndpoints
{
    private const string ReadyTag = "ready";
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(3);

    public static IServiceCollection AddSkarbnikHealth(this IServiceCollection services, IConfiguration configuration)
    {
        var postgres = RequiredConnectionString(configuration, "Postgres");
        var redis = RequiredConnectionString(configuration, "Redis");

        services.AddSingleton(_ => NpgsqlDataSource.Create(postgres));

        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redis);
            // Start even if Redis is down; readiness reports it instead of crashing the process.
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });

        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", HealthStatus.Unhealthy, [ReadyTag], CheckTimeout)
            .AddCheck<RedisHealthCheck>("redis", HealthStatus.Unhealthy, [ReadyTag], CheckTimeout)
            .AddFxFreshnessCheck(ReadyTag);

        return services;
    }

    public static IEndpointRouteBuilder MapSkarbnikHealth(this IEndpointRouteBuilder endpoints)
    {
        // Health endpoints are deliberately anonymous: orchestrators and the gateway call them without a session.
        // The response body is only "Healthy"/"Unhealthy"; details stay in the logs.
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(ReadyTag) })
            .AllowAnonymous();
        return endpoints;
    }

    internal static string RequiredConnectionString(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Connection string '{name}' is not configured (set ConnectionStrings__{name}).");
}
