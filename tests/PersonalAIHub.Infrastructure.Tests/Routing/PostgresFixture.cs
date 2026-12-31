using Microsoft.EntityFrameworkCore;
using Npgsql;
using PersonalAIHub.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Infrastructure.Tests.Routing;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    // One scratch database per test; the migrations are applied through EF, never to a configured database.
    public async Task<string> CreateMigratedDatabaseAsync(CancellationToken ct)
    {
        var name = "db_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await admin.OpenAsync(ct);
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync(ct);
        }

        var connectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = name,
            Pooling = false,
        }.ConnectionString;
        await using var context = NewContext(connectionString);
        await context.Database.MigrateAsync(ct);
        return connectionString;
    }

    internal static AppDbContext NewContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
}
