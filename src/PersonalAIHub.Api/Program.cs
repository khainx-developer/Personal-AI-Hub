using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PersonalAIHub.Api.Ai;
using PersonalAIHub.Api.Auth;
using PersonalAIHub.Api.Health;
using PersonalAIHub.Api.Logging;
using PersonalAIHub.Api.TestRecords;
using PersonalAIHub.Infrastructure.Ai;
using PersonalAIHub.Infrastructure.Health;
using PersonalAIHub.Infrastructure.Logging;
using PersonalAIHub.Infrastructure.Persistence;
using PersonalAIHub.Infrastructure.Routing;
using PersonalAIHub.Infrastructure.TestRecords;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddDependencyHealthChecks(builder.Configuration);
builder.Services.AddJsonConsoleLogging(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAdminAuth(builder.Configuration);
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddModelRouting();
builder.Services.AddTestRecords();
builder.Services.AddAiGateway(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAdminAuth();
app.MapAuthEndpoints();
app.MapAiEndpoints();
app.MapTestRecordEndpoints();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains(DependencyHealthChecksExtensions.ReadyTag),
    ResponseWriter = ReadinessResponseWriter.WriteAsync,
});

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("API host started in {EnvironmentName}", app.Environment.EnvironmentName));

app.Run();
