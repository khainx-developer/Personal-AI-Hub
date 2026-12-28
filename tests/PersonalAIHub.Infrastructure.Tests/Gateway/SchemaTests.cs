using Npgsql;

namespace PersonalAIHub.Infrastructure.Tests.Gateway;

[Collection(PostgresCollection.Name)]
public class SchemaTests(PostgresFixture postgres)
{
    private async Task<List<(string Column, string Type, string Nullable)>> ColumnsOf(string table)
    {
        await using var conn = new NpgsqlConnection(postgres.ConnectionString);
        await conn.OpenAsync(TestContext.Current.CancellationToken);
        await using var cmd = new NpgsqlCommand(
            "select column_name, data_type || coalesce('(' || character_maximum_length || ')', ''), is_nullable " +
            "from information_schema.columns where table_schema = 'public' and table_name = @t order by column_name", conn);
        cmd.Parameters.AddWithValue("t", table);
        await using var reader = await cmd.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<(string, string, string)>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return rows;
    }

    private async Task<List<string>> UniqueIndexDefs(string table)
    {
        await using var conn = new NpgsqlConnection(postgres.ConnectionString);
        await conn.OpenAsync(TestContext.Current.CancellationToken);
        await using var cmd = new NpgsqlCommand(
            "select indexdef from pg_indexes where schemaname = 'public' and tablename = @t and indexdef like '%UNIQUE%' " +
            "and indexname not like 'PK_%'", conn);
        cmd.Parameters.AddWithValue("t", table);
        await using var reader = await cmd.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var defs = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            defs.Add(reader.GetString(0));
        }

        return defs;
    }

    [Fact]
    public async Task Routing_rules_table_has_the_designed_columns() =>
        Assert.Equal(
            [
                ("enabled", "boolean", "NO"),
                ("id", "uuid", "NO"),
                ("model_name", "character varying(200)", "NO"),
                ("provider", "character varying(50)", "NO"),
                ("task_type", "character varying(50)", "NO"),
                ("updated_at", "timestamp with time zone", "NO"),
            ],
            await ColumnsOf("routing_rules"));

    [Fact]
    public async Task Model_capabilities_table_has_the_designed_columns() =>
        Assert.Equal(
            [
                ("avg_latency_ms", "integer", "YES"),
                ("capability", "character varying(50)", "NO"),
                ("enabled", "boolean", "NO"),
                ("id", "uuid", "NO"),
                ("max_context_tokens", "integer", "YES"),
                ("model_name", "character varying(200)", "NO"),
                ("provider", "character varying(50)", "NO"),
            ],
            await ColumnsOf("model_capabilities"));

    [Fact]
    public async Task Unique_indexes_exist()
    {
        var rules = Assert.Single(await UniqueIndexDefs("routing_rules"));
        Assert.Contains("(task_type)", rules);

        var caps = Assert.Single(await UniqueIndexDefs("model_capabilities"));
        Assert.Contains("(provider, model_name, capability)", caps);
    }
}
