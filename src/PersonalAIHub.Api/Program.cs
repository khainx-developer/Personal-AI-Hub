using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PersonalAIHub.Api.Auth;
using PersonalAIHub.Api.Health;
using PersonalAIHub.Api.Logging;
using PersonalAIHub.Infrastructure.Gateway;
using PersonalAIHub.Infrastructure.Health;
using PersonalAIHub.Infrastructure.Logging;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddDependencyHealthChecks(builder.Configuration);
builder.Services.AddJsonConsoleLogging(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAdminAuth(builder.Configuration);
builder.Services.AddModelRouter(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAdminAuth();
app.MapAuthEndpoints();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains(DependencyHealthChecksExtensions.ReadyTag),
    ResponseWriter = ReadinessResponseWriter.WriteAsync,
});

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("API host started in {EnvironmentName}", app.Environment.EnvironmentName));

app.Run();
