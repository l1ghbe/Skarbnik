// Skarbnik edge gateway: the single public entrypoint (SPEC §7.1).
// Routes /api, /hubs and /health to the API through YARP and serves the built SPA from wwwroot.
// Security headers, rate limiting and request size limits are added in step 3.2.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapReverseProxy();

// Client-side routes of the SPA (e.g. /invoices) fall back to index.html.
app.MapFallbackToFile("index.html");

app.Run();
