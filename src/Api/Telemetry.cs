using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Skarbnik.Core.Diagnostics;

namespace Skarbnik.Api;

/// <summary>
/// Traces, metrics and logs for the API (SPEC §13). Spans are always recorded, so the trace id is in every log line
/// and audit event; they leave the process only when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set (the compose
/// "observability" profile points it at the Aspire dashboard). The API trusts the incoming <c>traceparent</c>:
/// only the gateway can reach it, and the gateway never passes a browser's trace context on.
/// </summary>
internal static class Telemetry
{
    public static WebApplicationBuilder AddSkarbnikTelemetry(this WebApplicationBuilder builder)
    {
        // Console lines carry the trace and span id too, so a log line leads to its trace without the dashboard.
        builder.Logging.Configure(o => o.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId);
        builder.Logging.AddSimpleConsole(o => o.IncludeScopes = true);
        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.IncludeScopes = true;
        });

        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("skarbnik-api"))
            .WithTracing(t => t
                .AddSource(Tracing.SourceName)                      // background jobs: limits, demo events, FX sync
                .AddSource("Npgsql")                                // every SQL command (text only, never parameter values)
                .AddSource("Microsoft.AspNetCore.SignalR.Server")  // hub connections and invocations
                .AddAspNetCoreInstrumentation(o => o.Filter = http => !IsProbe(http))
                .AddHttpClientInstrumentation())                   // NBP API calls
            .WithMetrics(m => m
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddMeter("Npgsql"));

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            otel.UseOtlpExporter();
        }
        return builder;
    }

    // Docker health checks hit these every few seconds; as traces they would only bury the real ones.
    private static bool IsProbe(HttpContext http) => http.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal);
}
