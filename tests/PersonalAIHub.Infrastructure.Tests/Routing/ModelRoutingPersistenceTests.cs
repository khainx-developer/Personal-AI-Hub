using Microsoft.EntityFrameworkCore;
using Npgsql;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;
using PersonalAIHub.Infrastructure.Persistence;
using PersonalAIHub.Infrastructure.Routing;

namespace PersonalAIHub.Infrastructure.Tests.Routing;

public sealed class ModelRoutingPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static RoutingRule Rule(AiTaskType type, string model = "m1", string provider = "ollama") => new()
    {
        Id = new RoutingRuleId(Guid.NewGuid()),
        TaskType = type,
        Provider = provider,
        ModelName = model,
        CloudAllowed = false,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static ModelCapability Capability(AiTaskType type, string model = "m1", bool enabled = true) => new()
    {
        Id = new ModelCapabilityId(Guid.NewGuid()),
        Provider = "ollama",
        ModelName = model,
        Capability = type,
        Enabled = enabled,
    };

    private static async Task<List<string>> QueryAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var rows = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i))));
        }

        return rows;
    }

    [Fact]
    public async Task Migration_creates_all_tables_empty_and_without_cloud_rules()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);

        Assert.Equal(["__EFMigrationsHistory", "model_capabilities", "routing_rules", "test_records"],
            await QueryAsync(cs, "SELECT table_name FROM information_schema.tables WHERE table_schema='public' ORDER BY table_name"));
        Assert.Equal(["0"], await QueryAsync(cs, "SELECT count(*) FROM routing_rules"));
        Assert.Equal(["0"], await QueryAsync(cs, "SELECT count(*) FROM model_capabilities"));
        Assert.Empty(await QueryAsync(cs, "SELECT 1 FROM routing_rules WHERE default_provider <> 'ollama'"));
    }

    [Fact]
    public async Task Columns_match_the_design()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);

        Assert.Equal(
        [
            "cloud_allowed|boolean|NO",
            "complexity_threshold_override|jsonb|YES",
            "default_model|character varying|YES",
            "default_provider|character varying|NO",
            "id|uuid|NO",
            "task_type|character varying|NO",
            "updated_at|timestamp with time zone|NO",
        ], await QueryAsync(cs, Columns("routing_rules")));
        Assert.Equal(
        [
            "avg_latency_ms|integer|YES",
            "capability|character varying|NO",
            "cost_per_1k_input_tokens|numeric|YES",
            "cost_per_1k_output_tokens|numeric|YES",
            "enabled|boolean|NO",
            "id|uuid|NO",
            "max_context_tokens|integer|YES",
            "model_name|character varying|NO",
            "provider|character varying|NO",
        ], await QueryAsync(cs, Columns("model_capabilities")));
    }

    private static string Columns(string table) =>
        $"SELECT column_name, data_type, is_nullable FROM information_schema.columns WHERE table_name='{table}' ORDER BY column_name";

    [Fact]
    public async Task Rule_and_capability_round_trip()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        var rule = Rule(AiTaskType.SpeechToText);
        var capability = Capability(AiTaskType.SpeechToText);
        await using (var write = PostgresFixture.NewContext(cs))
        {
            write.AddRange(rule, capability);
            await write.SaveChangesAsync(Ct);
        }

        await using var read = PostgresFixture.NewContext(cs);
        var storedRule = await read.RoutingRules.SingleAsync(Ct);
        var storedCapability = await read.ModelCapabilities.SingleAsync(Ct);

        Assert.Equal(rule.Id, storedRule.Id);
        Assert.Equal(AiTaskType.SpeechToText, storedRule.TaskType);
        Assert.Equal("m1", storedRule.ModelName);
        Assert.False(storedRule.CloudAllowed);
        Assert.Equal(capability.Id, storedCapability.Id);
        Assert.Equal(AiTaskType.SpeechToText, storedCapability.Capability);
        Assert.True(storedCapability.Enabled);
    }

    [Fact]
    public async Task Rule_inserted_without_cloud_allowed_reads_back_as_false()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using (var connection = new NpgsqlConnection(cs))
        {
            await connection.OpenAsync(Ct);
            await using var insert = new NpgsqlCommand(
                "INSERT INTO routing_rules (id, task_type, default_provider, default_model, updated_at) " +
                "VALUES (@id, 'Chat', 'ollama', 'm1', now())", connection);
            insert.Parameters.AddWithValue("id", Guid.NewGuid());
            await insert.ExecuteNonQueryAsync(Ct);
        }

        await using var read = PostgresFixture.NewContext(cs);
        var stored = await read.RoutingRules.SingleAsync(Ct);

        Assert.False(stored.CloudAllowed);
    }

    [Fact]
    public async Task Task_type_is_stored_as_its_name()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using (var write = PostgresFixture.NewContext(cs))
        {
            write.Add(Rule(AiTaskType.TextToSpeech));
            await write.SaveChangesAsync(Ct);
        }

        Assert.Equal(["TextToSpeech"], await QueryAsync(cs, "SELECT task_type FROM routing_rules"));
    }

    [Fact]
    public async Task Router_returns_the_stored_decision_through_the_ef_store()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using (var write = PostgresFixture.NewContext(cs))
        {
            write.AddRange(Rule(AiTaskType.Chat, "llama-x"), Capability(AiTaskType.Chat, "llama-x"));
            await write.SaveChangesAsync(Ct);
        }

        await using var read = PostgresFixture.NewContext(cs);
        var router = new ModelRouter(new RoutingPolicy(), new EfRoutingRuleStore(read));

        var routed = Assert.IsType<RouteResult.Routed>(await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct));
        Assert.Equal("ollama", routed.Decision.Provider);
        Assert.Equal("llama-x", routed.Decision.Model);
        Assert.Equal(AiTaskType.Chat, routed.Decision.TaskType);

        Assert.IsType<RouteResult.NoRoute>(await router.RouteAsync(new RouteRequest(AiTaskType.Embedding, null), Ct));
    }

    [Fact]
    public async Task Duplicate_rule_for_a_task_type_is_rejected()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var context = PostgresFixture.NewContext(cs);
        context.AddRange(Rule(AiTaskType.Chat), Rule(AiTaskType.Chat, "m2"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Duplicate_capability_is_rejected()
    {
        var cs = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var context = PostgresFixture.NewContext(cs);
        context.AddRange(Capability(AiTaskType.Chat), Capability(AiTaskType.Chat));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));
    }
}

public sealed class MigrationSourceTests
{
    [Fact]
    public void AddModelRouter_up_has_no_drop_and_add_column_rename()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PersonalAIHub.Infrastructure")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var file = Directory.GetFiles(
            Path.Combine(dir.FullName, "src", "PersonalAIHub.Infrastructure", "Persistence", "Migrations"),
            "*_AddModelRouter.cs").Single();
        var source = File.ReadAllText(file);
        var up = source[source.IndexOf("void Up(", StringComparison.Ordinal)..source.IndexOf("void Down(", StringComparison.Ordinal)];

        Assert.DoesNotContain("DropColumn", up, StringComparison.Ordinal);
        Assert.DoesNotContain("InsertData", up, StringComparison.Ordinal);
    }
}
