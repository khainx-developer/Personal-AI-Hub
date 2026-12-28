using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PersonalAIHub.Worker.Tests;

public sealed class WorkerHealthTests
{
    [Fact]
    public async Task Health_check_service_reports_healthy_liveness()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddWorker();
        using var host = builder.Build();

        var service = host.Services.GetRequiredService<HealthCheckService>();
        var report = await service.CheckHealthAsync(ct);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Contains("liveness", report.Entries.Keys);
    }

    [Fact]
    public async Task Liveness_check_returns_healthy_with_provider_time()
    {
        var ct = TestContext.Current.CancellationToken;
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        var check = new WorkerLivenessHealthCheck(time);

        var result = await check.CheckHealthAsync(new HealthCheckContext(), ct);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(time.GetUtcNow(), result.Data["checkedAtUtc"]);
    }

    [Fact]
    public async Task Worker_start_logs_information_with_message_template()
    {
        var ct = TestContext.Current.CancellationToken;
        var provider = new CapturingLoggerProvider();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.AddProvider(provider);
        builder.Services.AddWorker();
        using var host = builder.Build();

        await host.StartAsync(ct);
        await host.StopAsync(ct);

        Assert.Contains(provider.Entries, e => e.Level == LogLevel.Information
            && e.Template == "Worker health report: {Status}"
            && e.Message == "Worker health report: Healthy");
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record LogEntry(LogLevel Level, string Message, string Template);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly List<LogEntry> _entries = [];

        public IReadOnlyList<LogEntry> Entries
        {
            get { lock (_entries) { return [.. _entries]; } }
        }

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var template = (state as IEnumerable<KeyValuePair<string, object?>>)?
                    .FirstOrDefault(kv => kv.Key == "{OriginalFormat}").Value as string ?? string.Empty;
                lock (owner._entries)
                {
                    owner._entries.Add(new LogEntry(logLevel, formatter(state, exception), template));
                }
            }
        }
    }
}
