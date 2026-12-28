using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PersonalAIHub.Worker;

internal sealed partial class StartupHealthReporter(
    HealthCheckService healthChecks, ILogger<StartupHealthReporter> logger) : IHostedService
{
    // Runs in the background so an unreachable dependency cannot hold up host startup.
    // Each probe is bounded by its own timeout, and StopAsync waits for the report so it is logged before exit.
    private Task? _report;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogStarted();
        _report = ReportAsync();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) =>
        _report is null ? Task.CompletedTask : _report.WaitAsync(cancellationToken);

    private async Task ReportAsync()
    {
        var report = await healthChecks.CheckHealthAsync(CancellationToken.None);
        LogHealthReport(report.Status);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker host started")]
    private partial void LogStarted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker health report: {Status}")]
    private partial void LogHealthReport(HealthStatus status);
}
