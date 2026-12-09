using System.Threading.Channels;

namespace Skarbnik.Core.Limits.Application;

/// <summary>Asks for a limit evaluation now, e.g. after new FX rates (SPEC F4: evaluate on every relevant change).</summary>
public interface ILimitEvaluationTrigger
{
    void Request();
}

/// <summary>Coalescing signal: any number of requests before the worker wakes up mean one evaluation.</summary>
public sealed class LimitEvaluationSignal : ILimitEvaluationTrigger
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public void Request() => _channel.Writer.TryWrite(true);

    public async Task WaitAsync(CancellationToken ct) => await _channel.Reader.ReadAsync(ct);
}
