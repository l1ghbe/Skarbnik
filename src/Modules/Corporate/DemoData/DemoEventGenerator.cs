using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Diagnostics;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Live;
using Skarbnik.Core.Tenancy;

namespace Skarbnik.Corporate.DemoData;

/// <summary>
/// Demo-only hosted service (SPEC F9): every <see cref="DemoGeneratorOptions.GeneratorInterval"/>, while someone is
/// watching live updates, one <see cref="LiveDemoStep"/> per tenant; then the change is published (live pushes) and
/// limits are re-evaluated. Each step is its own transaction, so a restart at any point is safe (AGENTS §4).
/// </summary>
internal sealed partial class DemoEventGenerator(
    IServiceScopeFactory scopes,
    ILiveAudience audience,
    ILimitEvaluationTrigger limits,
    TimeProvider time,
    IOptions<DemoGeneratorOptions> options,
    ILogger<DemoEventGenerator> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(options.Value.GeneratorInterval);
        using var timer = new PeriodicTimer(options.Value.GeneratorInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!audience.HasListeners)
            {
                continue;
            }

            foreach (var tenantId in Tenants.All)
            {
                await RunAsync(tenantId, stoppingToken);
            }
        }
    }

    private async Task RunAsync(Guid tenantId, CancellationToken ct)
    {
        using var activity = Tracing.StartJob("demo.event", tenantId);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantOverride>().TenantId = tenantId;
            var step = scope.ServiceProvider.GetRequiredService<LiveDemoStep>();
            if (await step.RunAsync(LiveDemoStep.Pick(Random.Shared), Random.Shared, ct) is { } change)
            {
                LogGenerated(change.Description);
                await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(change, ct);
                limits.Request();
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Tracing.Fail(activity, ex);
            LogStepFailed(ex, tenantId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo event generator is ON (every {Interval}): data changes are simulated")]
    private partial void LogStarted(TimeSpan interval);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo event: {Description}")]
    private partial void LogGenerated(string description);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo event step failed for tenant {TenantId}")]
    private partial void LogStepFailed(Exception ex, Guid tenantId);
}
