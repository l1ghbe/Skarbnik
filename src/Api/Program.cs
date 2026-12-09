// Skarbnik API host: composition root for all modules (ADR-001).
using System.Text.Json.Serialization;
using Skarbnik.Api.Health;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate;
using Skarbnik.Corporate.Api;
using Skarbnik.FxRates;

var builder = WebApplication.CreateBuilder(args);

// The one place that decides "today" (SPEC §6.1).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBusinessClock, WarsawBusinessClock>();
// Single demo tenant in the MVP; the tenant comes from the signed-in user later (SPEC §7.4).
builder.Services.AddSingleton<ITenantContext>(new FixedTenantContext(Tenants.Demo));

var postgres = HealthEndpoints.RequiredConnectionString(builder.Configuration, "Postgres");
builder.Services.AddCorporateModule(postgres);
builder.Services.AddFxRatesModule(builder.Configuration, postgres);

builder.Services.AddSkarbnikHealth(builder.Configuration);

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
    // TODO(spec): step 2.1 replaces this with "authenticated user in role Executive, Analyst or Viewer".
    // Until sign-in exists nothing is deployed publicly (ADR-002, step 3.3), so reads are open on purpose;
    // the endpoints already name the policy, so only this definition changes.
    .AddPolicy(Policies.RiskRead, policy => policy.RequireAssertion(_ => true));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The committed copy (src/Api/openapi/v1.json) is what clients are generated from.
    app.MapOpenApi().AllowAnonymous();
}

app.MapSkarbnikHealth();
app.MapCorporateEndpoints();

app.Run();

/// <summary>Entry point; public so endpoint tests can host the API in memory.</summary>
public partial class Program;
