using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PersonalAIHub.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Api.Tests;

public sealed class NoStartupMigrationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Regex Forbidden =
        new(@"\bMigrate(Async)?\b|EnsureCreated|ExecuteSqlRaw|ExecuteSqlInterpolated", RegexOptions.CultureInvariant);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PersonalAIHub.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("PersonalAIHub.slnx not found above the test output.");
    }

    [Theory]
    [InlineData("src/PersonalAIHub.Api")]
    [InlineData("src/PersonalAIHub.Worker")]
    [InlineData("src/PersonalAIHub.Infrastructure")]
    public void Host_sources_never_apply_migrations(string project)
    {
        var root = Path.Combine(RepoRoot(), project);
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(files);

        var hits = files
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return Forbidden.IsMatch(text);
            })
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public async Task Starting_the_api_leaves_an_empty_database_untouched()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync(Ct);
        using var factory = new AuthTestFactory
        {
            ExtraConfig = new Dictionary<string, string?> { [DependencyKeys.Postgres] = postgres.GetConnectionString() },
        };

        // Readiness opens a connection, so the host has started and used the database.
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/ready", Ct);
        Assert.True(response.IsSuccessStatusCode);

        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'", connection);
        var tables = (long)(await command.ExecuteScalarAsync(Ct))!;

        Assert.Equal(0, tables);
    }

    [Fact]
    public async Task Starting_the_api_against_a_migrated_empty_database_seeds_nothing()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync(Ct);
        using var factory = new AuthTestFactory
        {
            ExtraConfig = new Dictionary<string, string?> { [DependencyKeys.Postgres] = postgres.GetConnectionString() },
        };
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.Database.MigrateAsync(Ct);
        }

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/ready", Ct);
        Assert.True(response.IsSuccessStatusCode);

        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync(Ct);
        foreach (var table in new[] { "routing_rules", "model_capabilities" })
        {
            await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync(Ct))!);
        }
    }
}
