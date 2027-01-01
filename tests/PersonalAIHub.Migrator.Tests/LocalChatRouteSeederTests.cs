using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;
using PersonalAIHub.Infrastructure.Persistence;
using PersonalAIHub.Infrastructure.Routing;

namespace PersonalAIHub.Migrator.Tests;

public sealed class LocalChatRouteSeederTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static MigrationRunner NewRunner() => new(NullLogger<MigrationRunner>.Instance);

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(Ct))!;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<string> SeededDatabaseAsync()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync(Ct);
        Assert.Equal(MigrationExitCodes.Success, await NewRunner().RunAsync(connectionString, Ct));
        return connectionString;
    }

    [Fact]
    public async Task Seeds_exactly_one_rule_and_one_capability()
    {
        var connectionString = await SeededDatabaseAsync();

        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM routing_rules"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM model_capabilities"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString,
            "SELECT count(*) FROM routing_rules WHERE task_type = 'Chat' AND default_provider = 'ollama' " +
            "AND default_model = 'qwen2.5:3b' AND cloud_allowed = false"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString,
            "SELECT count(*) FROM model_capabilities WHERE provider = 'ollama' AND model_name = 'qwen2.5:3b' " +
            "AND capability = 'Chat' AND enabled = true"));
    }

    [Fact]
    public async Task Running_again_leaves_the_same_rows()
    {
        var connectionString = await SeededDatabaseAsync();
        var ruleId = await ScalarAsync<Guid>(connectionString, "SELECT id FROM routing_rules");
        var capabilityId = await ScalarAsync<Guid>(connectionString, "SELECT id FROM model_capabilities");

        Assert.Equal(MigrationExitCodes.Success, await NewRunner().RunAsync(connectionString, Ct));

        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM routing_rules"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM model_capabilities"));
        Assert.Equal(ruleId, await ScalarAsync<Guid>(connectionString, "SELECT id FROM routing_rules"));
        Assert.Equal(capabilityId, await ScalarAsync<Guid>(connectionString, "SELECT id FROM model_capabilities"));
    }

    [Fact]
    public async Task An_operator_edited_row_is_not_overwritten()
    {
        var connectionString = await SeededDatabaseAsync();
        await ExecuteAsync(connectionString, "UPDATE routing_rules SET default_model = 'operator-model'");
        await ExecuteAsync(connectionString, "UPDATE model_capabilities SET enabled = false");

        Assert.Equal(MigrationExitCodes.Success, await NewRunner().RunAsync(connectionString, Ct));

        Assert.Equal("operator-model", await ScalarAsync<string>(connectionString, "SELECT default_model FROM routing_rules"));
        Assert.False(await ScalarAsync<bool>(connectionString, "SELECT enabled FROM model_capabilities"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM routing_rules"));
        Assert.Equal(1L, await ScalarAsync<long>(connectionString, "SELECT count(*) FROM model_capabilities"));
    }

    [Fact]
    public async Task Model_router_resolves_the_seeded_route()
    {
        var connectionString = await SeededDatabaseAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
        var router = new ModelRouter(new RoutingPolicy(), new EfRoutingRuleStore(db));

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct);

        var routed = Assert.IsType<RouteResult.Routed>(result);
        Assert.Equal("ollama", routed.Decision.Provider);
        Assert.Equal("qwen2.5:3b", routed.Decision.Model);
    }

    [Fact]
    public void Seeded_model_matches_the_single_pinned_model()
    {
        var path = Path.Combine(RepoRoot(), "deploy", "backup", "models.txt");
        var models = File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToArray();

        Assert.Equal([LocalChatRouteSeeder.Model], models);
        Assert.Equal(ModelRouter.LocalProvider, "ollama");
        Assert.DoesNotContain("latest", models[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Seeding_adds_no_migration()
    {
        var dir = Path.Combine(RepoRoot(), "src", "PersonalAIHub.Infrastructure", "Persistence", "Migrations");
        var migrations = Directory.EnumerateFiles(dir, "*.cs")
            .Select(Path.GetFileName)
            .Where(n => !n!.EndsWith(".Designer.cs", StringComparison.Ordinal) && !n.EndsWith("Snapshot.cs", StringComparison.Ordinal))
            .Order()
            .ToList();

        Assert.Equal(2, migrations.Count);
        Assert.EndsWith("_Initial.cs", migrations[0], StringComparison.Ordinal);
        Assert.EndsWith("_AddModelRouter.cs", migrations[1], StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PersonalAIHub.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("PersonalAIHub.slnx not found above the test output.");
    }
}
