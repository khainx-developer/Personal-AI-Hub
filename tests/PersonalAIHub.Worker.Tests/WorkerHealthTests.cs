using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Worker.Tests;

public sealed class WorkerHealthTests
{
    [Fact]
    public async Task Health_check_service_reports_healthy_liveness()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddWorker(builder.Configuration);
        using var host = builder.Build();

        var service = host.Services.GetRequiredService<HealthCheckService>();
        var report = await service.CheckHealthAsync(ct);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Contains("liveness", report.Entries.Keys);
    }

    private static IHost BuildHost(params (string Key, string Value)[] settings)
    {
        var builder = Host.CreateApplicationBuilder();
        // Empty values override any dependency variables set on the machine running the tests.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = string.Empty,
            ["Qdrant:Url"] = string.Empty,
            ["Ollama:Url"] = string.Empty,
        });
        builder.Configuration.AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value));
        builder.Services.AddWorker(builder.Configuration);
        return builder.Build();
    }

    private static int ClosedPort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task Liveness_predicate_is_healthy()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = BuildHost();

        var report = await host.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(r => r.Tags.Contains("live"), ct);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Contains("liveness", report.Entries.Keys);
    }

    [Fact]
    public async Task Readiness_is_healthy_with_no_dependencies_configured()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = BuildHost();

        var report = await host.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(r => r.Tags.Contains("ready"), ct);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public async Task Readiness_is_unhealthy_for_a_dead_dependency_while_liveness_stays_healthy()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = BuildHost(("Qdrant:Url", $"http://127.0.0.1:{ClosedPort()}"));
        var service = host.Services.GetRequiredService<HealthCheckService>();

        var ready = await service.CheckHealthAsync(r => r.Tags.Contains("ready"), ct);
        var live = await service.CheckHealthAsync(r => r.Tags.Contains("live"), ct);

        Assert.Equal(HealthStatus.Unhealthy, ready.Status);
        Assert.Equal(HealthStatus.Unhealthy, ready.Entries["qdrant"].Status);
        Assert.Equal(HealthStatus.Healthy, live.Status);
    }

    [Theory]
    [InlineData("Qdrant:Url", "not a url")]
    [InlineData("Qdrant:Url", "ftp://x")]
    [InlineData("Qdrant:Url", "/relative")]
    [InlineData("Ollama:Url", "not a url")]
    [InlineData("Ollama:Url", "ftp://x")]
    [InlineData("Ollama:Url", "/relative")]
    public async Task Invalid_dependency_url_fails_host_start_naming_the_setting(string setting, string value)
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = BuildHost((setting, value));

        var ex = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(ct));

        Assert.Contains(setting, ex.Message, StringComparison.Ordinal);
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
        builder.Services.AddWorker(builder.Configuration);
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
