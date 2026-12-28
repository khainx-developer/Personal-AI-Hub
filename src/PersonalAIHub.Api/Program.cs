using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("API host started in {EnvironmentName}", app.Environment.EnvironmentName));

app.Run();
