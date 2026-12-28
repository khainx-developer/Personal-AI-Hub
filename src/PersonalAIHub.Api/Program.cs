using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PersonalAIHub.Api.Auth;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAdminAuth(builder.Configuration);

var app = builder.Build();

app.UseRateLimiter();
app.MapAuthEndpoints();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("API host started in {EnvironmentName}", app.Environment.EnvironmentName));

app.Run();
