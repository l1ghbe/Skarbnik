// Skarbnik API host: composition root for all modules (ADR-001).
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Skarbnik.Api;
using Skarbnik.Api.Health;
using Skarbnik.Api.Live;
using Skarbnik.Core;
using Skarbnik.Core.Events;
using Skarbnik.Core.Limits.Api;
using Skarbnik.Core.Limits.Application;
using Skarbnik.Core.Live;
using Skarbnik.Core.Security;
using Skarbnik.Core.Time;
using Skarbnik.Corporate;
using Skarbnik.Corporate.Api;
using Skarbnik.Corporate.Application;
using Skarbnik.FxRates;
using Skarbnik.Identity;
using Skarbnik.Identity.Api;

var builder = WebApplication.CreateBuilder(args);
builder.AddSkarbnikTelemetry(); // traces, metrics, logs (SPEC §13)

// The one place that decides "today" (SPEC §6.1).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBusinessClock, WarsawBusinessClock>();
var postgres = HealthEndpoints.RequiredConnectionString(builder.Configuration, "Postgres");
// Users, roles, BFF cookie, anti-forgery; the tenant comes from the signed-in user (SPEC §7.4).
var allowInsecureHttp = builder.Configuration.GetValue<bool>(IdentityModule.AllowInsecureHttpKey);
builder.Services.AddIdentityModule(postgres, allowInsecureHttp);

// SPEC §11: request bodies are capped at the gateway and here (1 MB; the largest real body is a sign-in or a comment).
builder.WebHost.ConfigureKestrel(o =>
{
    o.Limits.MaxRequestBodySize = 1024 * 1024;
    o.AddServerHeader = false; // no product banner (the gateway strips it from proxied answers too)
});

// The API is reachable only through the gateway (never published to the host). Trust X-Forwarded-Proto/For from
// private networks, so behind Caddy (TLS, ADR-002) and the gateway the API knows the browser used HTTPS.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 2; // Caddy, then the gateway
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var network in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8", "::1/128" })
    {
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});
builder.Services.AddCorporateModule(builder.Configuration, postgres);
builder.Services.AddCoreModule(builder.Configuration, postgres);
builder.Services.AddFxRatesModule(builder.Configuration, postgres);

builder.Services.AddSkarbnikHealth(builder.Configuration);

// Live updates (SPEC §7.3): /hubs/risk, enum names on the wire like the REST API, Redis backplane so pushes reach
// clients connected to any API instance.
var signalR = builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
if (builder.Configuration.GetValue("SignalR:RedisBackplane", defaultValue: true))
{
    signalR.AddStackExchangeRedis(
        HealthEndpoints.RequiredConnectionString(builder.Configuration, "Redis"),
        o => o.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("skarbnik-signalr"));
}

builder.Services.AddSingleton<LiveAudience>();
builder.Services.AddSingleton<ILiveAudience>(sp => sp.GetRequiredService<LiveAudience>());
builder.Services.AddScoped<IEventHandler<InvoicesChanged>, InvoicesChangedPush>();
builder.Services.AddScoped<IEventHandler<AlertsChanged>, AlertsChangedPush>();

// Enums as names ("AR", "EUR"), never numbers. Strict numbers: the web defaults also accept "12" for 12,
// which makes OpenAPI describe every integer as "number | string" for generated clients.
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
// RFC 9457 Problem Details for errors; no stack traces outside Development (SPEC §11).
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1");

builder.Services.AddAuthorizationBuilder()
    // Deny by default (SPEC §11): an endpoint that names no policy still requires a signed-in user.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Policies.RiskRead, p => p.RequireAuthenticatedUser().RequireRole(Roles.All))
    .AddPolicy(Policies.AlertsAcknowledge, p => p.RequireAuthenticatedUser().RequireRole(Roles.Executive, Roles.Analyst))
    .AddPolicy(Policies.LimitsManage, p => p.RequireAuthenticatedUser().RequireRole(Roles.Executive))
    .AddPolicy(Policies.Import, p => p.RequireAuthenticatedUser().RequireRole(Roles.Executive));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
if (allowInsecureHttp)
{
    app.Logger.LogWarning("{Setting} is on: session and anti-forgery cookies are not Secure on plain HTTP. Local stack and CI only.",
        IdentityModule.AllowInsecureHttpKey);
}
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    // The committed copy (src/Api/openapi/v1.json) is what clients are generated from.
    app.MapOpenApi().AllowAnonymous();
}

app.MapSkarbnikHealth();
app.MapAuthEndpoints();
app.MapCorporateEndpoints();
app.MapLimitsEndpoints();
app.MapScenarioEndpoints();
app.MapHub<RiskHub>(RiskHub.Path).RequireAuthorization(Policies.RiskRead);

app.Run();

/// <summary>Entry point; public so endpoint tests can host the API in memory.</summary>
public partial class Program;
