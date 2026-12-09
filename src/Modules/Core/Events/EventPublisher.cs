using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Skarbnik.Core.Events;

/// <summary>Handles one in-process event type (SPEC §7.3: data change → domain event → pushes, evaluation).</summary>
public interface IEventHandler<in TEvent>
{
    Task HandleAsync(TEvent @event, CancellationToken ct);
}

/// <summary>
/// In-process event bus (ADR-001: modules talk through public contracts and in-process events). Publish after the
/// change is committed: handlers are side effects (pushes, recalculation) and never undo the change.
/// </summary>
public interface IEventPublisher
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct)
        where TEvent : notnull;
}

/// <summary>
/// Runs every registered handler in the publisher's DI scope, so handlers see the same tenant. One failing handler
/// is logged and does not stop the others.
/// </summary>
internal sealed partial class ScopedEventPublisher(IServiceProvider services, ILogger<ScopedEventPublisher> logger)
    : IEventPublisher
{
    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct)
        where TEvent : notnull
    {
        foreach (var handler in services.GetServices<IEventHandler<TEvent>>())
        {
            try
            {
                await handler.HandleAsync(@event, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                LogHandlerFailed(ex, handler.GetType().Name, typeof(TEvent).Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Event handler {Handler} failed for {Event}")]
    private partial void LogHandlerFailed(Exception ex, string handler, string @event);
}
