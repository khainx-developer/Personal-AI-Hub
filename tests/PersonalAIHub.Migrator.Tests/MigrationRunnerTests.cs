using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Migrator.Tests;

public sealed class MigrationRunnerTests
{
    private const string Marker = "marker-password-do-not-leak";

    [Fact]
    public async Task Returns_zero_and_creates_the_schema_when_migrations_apply()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var container = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await container.StartAsync(ct);
        var logs = new List<string>();

        var exit = await MigrationRunner.RunAsync(container.GetConnectionString(), new ListLogger(logs), ct);

        Assert.Equal(0, exit);
        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(
            "select count(*) from information_schema.tables where table_name in ('routing_rules','model_capabilities')",
            connection);
        Assert.Equal(2L, await command.ExecuteScalarAsync(ct));

        // A second run on an up-to-date database is a no-op that still succeeds.
        Assert.Equal(0, await MigrationRunner.RunAsync(container.GetConnectionString(), new ListLogger(logs), ct));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Returns_non_zero_when_the_connection_string_is_missing(string? connectionString)
    {
        var logs = new List<string>();

        var exit = await MigrationRunner.RunAsync(connectionString, new ListLogger(logs), TestContext.Current.CancellationToken);

        Assert.NotEqual(0, exit);
        Assert.Contains(logs, l => l.Contains("ConnectionStrings__Postgres"));
    }

    [Theory]
    [InlineData("this is not a connection string")]
    [InlineData($"Host=127.0.0.1;Port=1;Username=u;Password={Marker};Database=d;Timeout=2")]
    public async Task Returns_non_zero_and_leaks_no_secret_when_the_connection_string_is_invalid(string connectionString)
    {
        var logs = new List<string>();

        var exit = await MigrationRunner.RunAsync(connectionString, new ListLogger(logs), TestContext.Current.CancellationToken);

        Assert.NotEqual(0, exit);
        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, l => l.Contains(Marker) || l.Contains(connectionString));
    }

    private sealed class ListLogger(List<string> sink) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            sink.Add(formatter(state, exception) + (exception is null ? "" : exception.ToString()));
    }
}
