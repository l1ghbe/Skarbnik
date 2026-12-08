// Skarbnik API host: composition root for all modules.
// Endpoints and the SignalR hub are added in later steps (SPEC §16).
using Skarbnik.Api.Health;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSkarbnikHealth(builder.Configuration);

var app = builder.Build();

app.MapSkarbnikHealth();

app.Run();
