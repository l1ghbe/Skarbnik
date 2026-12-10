using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Skarbnik.Gateway;

/// <summary>
/// Traces, metrics and logs for the gateway (SPEC §13). Every request starts a new trace here: a browser's
/// <c>traceparent</c> is ignored, because the trace id becomes the audit correlation id and must not be chosen by the
/// client. YARP passes the trace on to the API. The trace id goes back to the browser in <c>traceresponse</c>
/// (W3C Trace Context level 2), so a user or support can quote it.
/// </summary>
public static class Telemetry
{
    public const string TraceResponseHeader = "traceresponse";

    public static WebApplicationBuilder AddSkarbnikTelemetry(this WebApplicationBuilder builder)
    {
        // Incoming requests: ASP.NET reads trace context with the propagator from DI. A null propagator makes every
        // request a root. Outgoing (YARP to the API) uses DistributedContextPropagator.Current and still injects it.
        builder.Services.AddSingleton<DistributedContextPropagator>(new IgnoreIncomingPropagator());
        // OpenTelemetry's ASP.NET instrumentation extracts trace context again with its own propagator and would
        // re-parent the request onto the browser's trace (a test caught this). Give it one that reads nothing.
        Sdk.SetDefaultTextMapPropagator(new CompositeTextMapPropagator([]));

        builder.Logging.Configure(o => o.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId);
        builder.Logging.AddSimpleConsole(o => o.IncludeScopes = true);
        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.IncludeScopes = true;
        });

        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("skarbnik-gateway"))
            .WithTracing(t => t
                .AddSource("Yarp.ReverseProxy")
                .AddAspNetCoreInstrumentation(o => o.Filter = http => !IsProbe(http))
                .AddHttpClientInstrumentation())
            .WithMetrics(m => m
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            otel.UseOtlpExporter();
        }
        return builder;
    }

    /// <summary>Adds <c>traceresponse</c> to every answer that has a trace.</summary>
    public static WebApplication UseTraceResponse(this WebApplication app)
    {
        app.Use((http, next) =>
        {
            http.Response.OnStarting(() =>
            {
                if (Activity.Current is { } activity && activity.TraceId != default)
                {
                    http.Response.Headers[TraceResponseHeader] = $"00-{activity.TraceId.ToHexString()}-{activity.SpanId.ToHexString()}-00";
                }
                return Task.CompletedTask;
            });
            return next(http);
        });
        return app;
    }

    /// <summary>Reads no trace context and baggage from a request; used only for what the gateway receives.</summary>
    private sealed class IgnoreIncomingPropagator : DistributedContextPropagator
    {
        public override IReadOnlyCollection<string> Fields { get; } = [];

        public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
        {
        }

        public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
        {
            traceId = null;
            traceState = null;
        }

        public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter) => null;
    }

    private static bool IsProbe(HttpContext http) => http.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal);
}
