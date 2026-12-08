// Skarbnik API host: composition root for all modules.
// Endpoints, health checks and the SignalR hub are added in later steps (SPEC §16).
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

app.Run();
