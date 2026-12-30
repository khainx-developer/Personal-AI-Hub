using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Migrator.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    // Each test gets its own empty database so tests do not depend on each other.
    public async Task<string> CreateEmptyDatabaseAsync(CancellationToken ct)
    {
        var name = "db_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(ConnectionString))
        {
            await admin.OpenAsync(ct);
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync(ct);
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name, Pooling = false }.ConnectionString;
    }
}

public sealed class MigrationRunnerTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string Placeholder =
        "Host=localhost;Port=1;Database=placeholder;Username=placeholder;Password=placeholder;Timeout=2";

    private static (MigrationRunner Runner, ListLoggerProvider Logs) NewRunner()
    {
        var logs = new ListLoggerProvider();
        var factory = LoggerFactory.Create(b => b.AddProvider(logs));
        return (new MigrationRunner(factory.CreateLogger<MigrationRunner>()), logs);
    }

    private static async Task<List<string>> TablesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name",
            connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var tables = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    private static async Task<List<string>> HistoryAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var ids = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    [Fact]
    public async Task Applies_the_initial_migration_to_an_empty_database()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync(Ct);
        var (runner, _) = NewRunner();

        var exit = await runner.RunAsync(connectionString, Ct);

        Assert.Equal(MigrationExitCodes.Success, exit);
        Assert.Equal(["__EFMigrationsHistory"], await TablesAsync(connectionString));
        var history = await HistoryAsync(connectionString);
        var only = Assert.Single(history);
        Assert.EndsWith("_Initial", only, StringComparison.Ordinal);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT column_name FROM information_schema.columns WHERE table_name = '__EFMigrationsHistory' ORDER BY column_name",
            connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var columns = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            columns.Add(reader.GetString(0));
        }

        Assert.Equal(["MigrationId", "ProductVersion"], columns);
    }

    [Fact]
    public async Task Running_twice_succeeds_and_changes_nothing()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync(Ct);
        var (runner, _) = NewRunner();

        var first = await runner.RunAsync(connectionString, Ct);
        var tablesAfterFirst = await TablesAsync(connectionString);
        var historyAfterFirst = await HistoryAsync(connectionString);
        var second = await runner.RunAsync(connectionString, Ct);

        Assert.Equal(MigrationExitCodes.Success, first);
        Assert.Equal(MigrationExitCodes.Success, second);
        Assert.Equal(tablesAfterFirst, await TablesAsync(connectionString));
        Assert.Equal(historyAfterFirst, await HistoryAsync(connectionString));
        Assert.Single(historyAfterFirst);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Missing_connection_string_applies_nothing(string? connectionString)
    {
        var untouched = await postgres.CreateEmptyDatabaseAsync(Ct);
        var (runner, _) = NewRunner();

        var exit = await runner.RunAsync(connectionString, Ct);

        Assert.Equal(MigrationExitCodes.MissingConnectionString, exit);
        Assert.NotEqual(0, exit);
        Assert.Empty(await TablesAsync(untouched));
    }

    [Fact]
    public async Task Unreachable_database_fails_without_logging_the_connection_string()
    {
        var (runner, logs) = NewRunner();

        var exit = await runner.RunAsync(Placeholder, Ct);

        Assert.Equal(MigrationExitCodes.Failed, exit);
        Assert.NotEmpty(logs.Messages);
        Assert.All(logs.Messages, m =>
        {
            Assert.DoesNotContain("placeholder", m, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password", m, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void Connection_argument_is_picked_up()
    {
        var result = ConnectionStringSource.Resolve(["--connection", "from-arg"], _ => null);

        Assert.Equal("from-arg", result);
    }

    [Fact]
    public void Environment_variable_is_picked_up_without_an_argument()
    {
        var result = ConnectionStringSource.Resolve([], name => name == "ConnectionStrings__Postgres" ? "from-env" : null);

        Assert.Equal("from-env", result);
    }

    [Fact]
    public void Argument_wins_over_environment_variable()
    {
        var result = ConnectionStringSource.Resolve(["--connection", "from-arg"], _ => "from-env");

        Assert.Equal("from-arg", result);
    }

    [Fact]
    public void Nothing_given_resolves_to_null()
    {
        Assert.Null(ConnectionStringSource.Resolve([], _ => null));
    }
}

internal sealed class ListLoggerProvider : ILoggerProvider
{
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages
    {
        get { lock (_messages) { return [.. _messages]; } }
    }

    public ILogger CreateLogger(string categoryName) => new ListLogger(this);

    public void Dispose()
    {
    }

    private sealed class ListLogger(ListLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (owner._messages)
            {
                owner._messages.Add(formatter(state, exception));
            }
        }
    }
}
