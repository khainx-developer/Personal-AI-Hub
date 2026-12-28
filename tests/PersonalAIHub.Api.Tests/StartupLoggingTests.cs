using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PersonalAIHub.Api.Tests;

public sealed class StartupLoggingTests
{
    [Fact]
    public void Api_start_logs_information_with_message_template()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(provider)));

        using var client = factory.CreateClient();

        var entry = Assert.Single(provider.Entries, e => e.Level == LogLevel.Information
            && e.Template.Contains("{EnvironmentName}", StringComparison.Ordinal));
        Assert.StartsWith("API host started in ", entry.Message, StringComparison.Ordinal);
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
