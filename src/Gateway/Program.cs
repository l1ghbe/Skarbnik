// Skarbnik edge gateway: the single public entrypoint.
// YARP routing, security headers and rate limiting are added in later steps (SPEC §7.1, §16).
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

app.Run();
