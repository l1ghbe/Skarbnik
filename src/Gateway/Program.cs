// Skarbnik edge gateway: the single public entrypoint (SPEC §7.1).
// Routes /api, /hubs and /health to the API through YARP and serves the built SPA from wwwroot
// (precompressed, with cache headers: StaticAssets). Every response gets
// the security headers; requests are rate-limited and size-limited here before they reach the API (step 3.2).
using Skarbnik.Gateway;

var builder = WebApplication.CreateBuilder(args);
builder.AddSkarbnikTelemetry(); // traces, metrics, logs (SPEC §13)

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = builder.Configuration.GetSection("Edge").Get<EdgeOptions>()?.MaxRequestBodyBytes ?? new EdgeOptions().MaxRequestBodyBytes;
});

builder.Services.AddEdgeSecurity(builder.Configuration);
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseTraceResponse();
app.UseEdgeSecurity();
app.UseWebSockets();
app.UseDefaultFiles();
app.UsePrecompressedStaticFiles();

app.MapReverseProxy();

// Client-side routes of the SPA (e.g. /invoices) fall back to index.html.
app.MapFallbackToFile("index.html", StaticAssets.Options());

app.Run();

/// <summary>Entry point, visible to the gateway tests.</summary>
public partial class Program;
