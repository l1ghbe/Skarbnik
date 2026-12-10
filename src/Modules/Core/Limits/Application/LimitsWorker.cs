using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Diagnostics;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Core.Limits.Application;

public sealed class LimitsOptions
{
    public const string Section = "Limits";

    /// <summary>Scheduled evaluation (SPEC F4: "and on a schedule"); changes trigger it sooner.</summary>
    public TimeSpan EvaluationInterval { get; set; } = TimeSpan.FromMinutes(5);

    public bool WorkerEnabled { get; set; } = true;
}

/// <summary>
/// Evaluates limits on start, on every <see cref="LimitsOptions.EvaluationInterval"/>, and whenever
/// <see cref="ILimitEvaluationTrigger"/> is asked — one tenant at a time, each in its own DI scope.
/// </summary>
internal sealed partial class LimitsWorker(
    IServiceScopeFactory scopes,
    LimitEvaluationSignal signal,
    TimeProvider time,
    IOptions<LimitsOptions> options,
    ILogger<LimitsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var tenantId in Tenants.All)
            {
                await RunAsync(tenantId, stoppingToken);
            }

            using var wake = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var tick = Task.Delay(options.Value.EvaluationInterval, time, wake.Token);
            await Task.WhenAny(tick, signal.WaitAsync(wake.Token));
            await wake.CancelAsync();
        }
    }

    private async Task RunAsync(Guid tenantId, CancellationToken ct)
    {
        using var activity = Tracing.StartJob("limits.evaluate", tenantId);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantOverride>().TenantId = tenantId;
            await scope.ServiceProvider.GetRequiredService<LimitEngine>().EvaluateAsync(ct);
        }
        catch (DbUpdateException ex) when (!ct.IsCancellationRequested)
        {
            // A concurrent acknowledgement or evaluation won; the next run starts from the new state.
            Tracing.Fail(activity, ex);
            LogConflict(ex, tenantId);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Tracing.Fail(activity, ex);
            LogRunFailed(ex, tenantId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Limit evaluation for tenant {TenantId} lost a concurrent update; will retry")]
    private partial void LogConflict(Exception ex, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Limit evaluation for tenant {TenantId} failed")]
    private partial void LogRunFailed(Exception ex, Guid tenantId);
}
