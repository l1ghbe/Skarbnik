using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skarbnik.Core.Diagnostics;
using Skarbnik.Core.Limits.Application;

namespace Skarbnik.FxRates.Application;

/// <summary>
/// Hosted worker inside the API (ADR-001): syncs on start, then every <see cref="FxRatesOptions.PollInterval"/>.
/// Each run gets its own DI scope, so the DbContext and the HTTP client are fresh every time.
/// </summary>
internal sealed partial class FxRatesWorker(
    IServiceScopeFactory scopes,
    ILimitEvaluationTrigger limits,
    TimeProvider time,
    IOptions<FxRatesOptions> options,
    ILogger<FxRatesWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval, time);
        do
        {
            using var activity = Tracing.StartJob("fxrates.sync");
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<FxRatesSync>().RunOnceAsync(stoppingToken) > 0)
                {
                    limits.Request(); // new rates move exposure, concentration and the forecast (SPEC F4)
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Never let one failed run (e.g. the database restarting) stop the worker.
                Tracing.Fail(activity, ex);
                LogRunFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "FX rates sync run failed")]
    private partial void LogRunFailed(Exception ex);
}
