// Skarbnik API host: composition root for all modules.
// Endpoints and the SignalR hub are added in later steps (SPEC §16).
using Skarbnik.Api.Health;
using Skarbnik.Core.Time;
using Skarbnik.FxRates;

var builder = WebApplication.CreateBuilder(args);

// The one place that decides "today" (SPEC §6.1).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBusinessClock, WarsawBusinessClock>();

var postgres = HealthEndpoints.RequiredConnectionString(builder.Configuration, "Postgres");
builder.Services.AddFxRatesModule(builder.Configuration, postgres);

builder.Services.AddSkarbnikHealth(builder.Configuration);

var app = builder.Build();

app.MapSkarbnikHealth();

app.Run();
