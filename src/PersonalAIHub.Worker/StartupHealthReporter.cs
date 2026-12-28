using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PersonalAIHub.Worker;

internal sealed partial class StartupHealthReporter(
    HealthCheckService healthChecks, ILogger<StartupHealthReporter> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        LogStarted();
        var report = await healthChecks.CheckHealthAsync(cancellationToken);
        LogHealthReport(report.Status);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker host started")]
    private partial void LogStarted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker health report: {Status}")]
    private partial void LogHealthReport(HealthStatus status);
}
