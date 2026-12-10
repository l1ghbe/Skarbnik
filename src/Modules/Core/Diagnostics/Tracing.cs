using System.Diagnostics;

namespace Skarbnik.Core.Diagnostics;

/// <summary>
/// The application's own spans (background work that no HTTP request starts) and the correlation id written to audit
/// events (SPEC §13). The host decides whether anything listens and where spans go (OpenTelemetry in Api/Telemetry.cs).
/// </summary>
public static class Tracing
{
    public const string SourceName = "Skarbnik";

    public static readonly ActivitySource Source = new(SourceName);

    /// <summary>
    /// Starts a new trace for one run of a background job (never a child of whatever ran before on this flow).
    /// Null when nothing listens, e.g. in unit tests.
    /// </summary>
    public static Activity? StartJob(string name, Guid? tenantId = null)
    {
        Activity.Current = null;
        var activity = Source.StartActivity(name, ActivityKind.Internal);
        if (tenantId is { } tenant)
        {
            activity?.SetTag("skarbnik.tenant_id", tenant);
        }
        return activity;
    }

    /// <summary>Marks the span as failed; the exception itself is in the log record with the same trace id.</summary>
    public static void Fail(Activity? activity, Exception ex) =>
        activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);

    /// <summary>
    /// The id that ties an audit event to its trace: the current W3C trace id (32 hex characters), so the request or
    /// job that caused the event can be found in the traces. A fresh random id when nothing is tracing.
    /// </summary>
    public static string CorrelationId() =>
        Activity.Current is { } activity && activity.TraceId != default
            ? activity.TraceId.ToHexString()
            : ActivityTraceId.CreateRandom().ToHexString();
}
