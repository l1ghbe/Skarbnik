using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Skarbnik.Api.Health;

/// <summary>Readiness: PostgreSQL accepts a connection and answers a trivial query.</summary>
internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or TimeoutException)
        {
            // Only the exception type is reported; messages can contain host names or user names.
            return HealthCheckResult.Unhealthy($"PostgreSQL unavailable ({ex.GetType().Name})");
        }
    }
}
