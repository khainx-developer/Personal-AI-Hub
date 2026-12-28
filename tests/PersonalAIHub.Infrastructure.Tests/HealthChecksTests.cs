using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Tests;

public sealed class HealthChecksTests
{
    private const string Marker = "marker-password-do-not-leak";

    [Fact]
    public async Task Probe_failures_leak_no_connection_details()
    {
        var ct = TestContext.Current.CancellationToken;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = $"Host=127.0.0.1;Port={port};Username=u;Password={Marker};Database=d;Timeout=2",
            ["Qdrant:Url"] = $"http://127.0.0.1:{port}",
            ["Ollama:Url"] = $"http://127.0.0.1:{port}",
        }).Build();
        var logs = new List<string>();
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new ListProvider(logs)));
        services.AddDependencyHealthChecks(config);
        using var sp = services.BuildServiceProvider();

        var report = await sp.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(r => r.Tags.Contains("ready"), ct);

        Assert.Equal(3, report.Entries.Count);
        Assert.All(report.Entries.Values, e =>
        {
            Assert.Equal(HealthStatus.Unhealthy, e.Status);
            Assert.Null(e.Exception);
            Assert.DoesNotContain(Marker, e.Description ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("127.0.0.1", e.Description ?? string.Empty, StringComparison.Ordinal);
        });

        Assert.DoesNotContain(logs, l => l.Contains(Marker, StringComparison.Ordinal));
    }

    private sealed class ListProvider(List<string> sink) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(sink);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<string> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (sink)
                {
                    sink.Add(formatter(state, exception) + exception);
                }
            }
        }
    }
}
