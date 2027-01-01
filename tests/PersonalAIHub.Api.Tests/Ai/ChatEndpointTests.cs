using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using PersonalAIHub.Application.Ai;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;
using PersonalAIHub.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PersonalAIHub.Api.Tests.Ai;

public sealed class ChatEndpointTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class StubStore : IRoutingRuleStore
    {
        public List<AiTaskType> RuleLookups { get; } = [];

        public RoutingRule? Rule { get; set; } = new()
        {
            TaskType = AiTaskType.Chat,
            Provider = "ollama",
            ModelName = "qwen2.5:3b",
            CloudAllowed = false,
        };

        public ModelCapability? Capability { get; set; } = new()
        {
            Provider = "ollama",
            ModelName = "qwen2.5:3b",
            Capability = AiTaskType.Chat,
            Enabled = true,
        };

        public Task<RoutingRule?> FindRuleAsync(AiTaskType taskType, CancellationToken ct)
        {
            RuleLookups.Add(taskType);
            return Task.FromResult(Rule);
        }

        public Task<ModelCapability?> FindCapabilityAsync(string provider, string model, AiTaskType capability, CancellationToken ct) =>
            Task.FromResult(Capability);
    }

    private sealed class FakeProvider : IChatProvider
    {
        public string Name => "ollama";

        public int Calls { get; private set; }

        public string Reply { get; set; } = "a reply";

        public ChatProviderException? Throw { get; set; }

        public Task<ChatCompletion> CompleteAsync(string model, string prompt, CancellationToken ct)
        {
            Calls++;
            return Throw is null ? Task.FromResult(new ChatCompletion(Reply)) : Task.FromException<ChatCompletion>(Throw);
        }
    }

    private static (WebApplicationFactory<Program> Factory, AuthTestFactory Root) Build(
        StubStore? store = null, FakeProvider? provider = null, Dictionary<string, string?>? config = null)
    {
        var root = new AuthTestFactory { ExtraConfig = config ?? [] };
        var factory = root.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            if (store is not null)
            {
                s.RemoveAll<IRoutingRuleStore>();
                s.AddScoped<IRoutingRuleStore>(_ => store);
            }

            if (provider is not null)
            {
                s.RemoveAll<IChatProvider>();
                s.AddSingleton<IChatProvider>(provider);
            }
        }));
        return (factory, root);
    }

    private static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = AuthTestFactory.Username, password = AuthTestFactory.Password }, Ct);
        client.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
        return client;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string json) =>
        client.PostAsync("/api/ai/chat", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);

    private static string PromptJson(string prompt) => JsonSerializer.Serialize(new { prompt });

    [Fact]
    public async Task Signed_in_call_returns_the_four_fields()
    {
        var provider = new FakeProvider();
        var store = new StubStore();
        var (factory, root) = Build(store, provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal("a reply", body.GetProperty("reply").GetString());
        Assert.Equal("ollama", body.GetProperty("provider").GetString());
        Assert.Equal("qwen2.5:3b", body.GetProperty("model").GetString());
        Assert.False(body.GetProperty("truncated").GetBoolean());
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task Extra_body_fields_do_not_change_the_route()
    {
        var store = new StubStore();
        var provider = new FakeProvider();
        var (factory, root) = Build(store, provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client,
            """{"prompt":"hello","provider":"cloud","model":"big","taskType":"ComplexReasoning"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal("ollama", body.GetProperty("provider").GetString());
        Assert.Equal("qwen2.5:3b", body.GetProperty("model").GetString());
        Assert.Equal([AiTaskType.Chat], store.RuleLookups);
    }

    [Fact]
    public async Task Without_a_session_the_call_is_rejected_and_the_provider_is_not_called()
    {
        var provider = new FakeProvider();
        var (factory, root) = Build(new StubStore(), provider);
        using var _ = root;
        using var f = factory;
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, provider.Calls);
    }

    [Theory]
    [InlineData("""{"prompt":""}""")]
    [InlineData("""{"prompt":"   "}""")]
    [InlineData("""{}""")]
    [InlineData("""{"prompt":null}""")]
    public async Task Empty_or_missing_prompt_is_400_and_the_provider_is_not_called(string json)
    {
        var provider = new FakeProvider();
        var (factory, root) = Build(new StubStore(), provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Prompt_of_8000_chars_is_accepted_and_8001_is_rejected()
    {
        var provider = new FakeProvider();
        var (factory, root) = Build(new StubStore(), provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var ok = await PostAsync(client, PromptJson(new string('a', 8000)));
        using var tooLong = await PostAsync(client, PromptJson(new string('a', 8001)));

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task A_non_positive_limit_fails_start_up()
    {
        var (factory, root) = Build(config: new() { ["Ollama:MaxPromptChars"] = "0" });
        using var _ = root;
        using var f = factory;

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task No_route_is_422_with_the_reason_and_no_provider_call(bool noRule, bool disabled)
    {
        var store = new StubStore();
        if (noRule)
        {
            store.Rule = null;
        }

        if (disabled)
        {
            store.Capability = new ModelCapability
            {
                Provider = "ollama",
                ModelName = "qwen2.5:3b",
                Capability = AiTaskType.Chat,
                Enabled = false,
            };
        }

        var provider = new FakeProvider();
        var (factory, root) = Build(store, provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var detail = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("detail").GetString();
        Assert.False(string.IsNullOrWhiteSpace(detail));
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Non_local_rule_without_cloud_permission_is_422_and_no_adapter_runs()
    {
        var store = new StubStore
        {
            Rule = new RoutingRule { TaskType = AiTaskType.Chat, Provider = "other", ModelName = "m", CloudAllowed = false },
            Capability = new ModelCapability { Provider = "other", ModelName = "m", Capability = AiTaskType.Chat, Enabled = true },
        };
        var provider = new FakeProvider();
        var (factory, root) = Build(store, provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, provider.Calls);
    }

    [Theory]
    [InlineData(ChatFailureKind.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ChatFailureKind.Timeout, HttpStatusCode.GatewayTimeout)]
    [InlineData(ChatFailureKind.BadResponse, HttpStatusCode.BadGateway)]
    public async Task Provider_failures_map_to_generic_status_codes(ChatFailureKind kind, HttpStatusCode expected)
    {
        var provider = new FakeProvider { Throw = new ChatProviderException(kind, "internal detail at Some.Stack.Frame") };
        var (factory, root) = Build(new StubStore(), provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(expected, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("internal detail", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Some.Stack.Frame", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reply_over_the_output_limit_is_truncated()
    {
        var provider = new FakeProvider { Reply = new string('x', 4001) };
        var (factory, root) = Build(new StubStore(), provider);
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(4000, body.GetProperty("reply").GetString()!.Length);
        Assert.True(body.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task Unreachable_ollama_is_503_through_the_real_adapter()
    {
        var (factory, root) = Build(new StubStore(),
            config: new() { ["Ollama:Url"] = TestPorts.ClosedUrl() });
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Ollama_that_never_answers_is_504_after_the_shortened_timeout()
    {
        await using var hang = await StartHangingServerAsync();
        var (factory, root) = Build(new StubStore(), config: new()
        {
            ["Ollama:Url"] = hang.Url,
            ["Ollama:RequestTimeout"] = "00:00:01",
        });
        using var _ = root;
        using var f = factory;
        using var client = await SignedInAsync(factory);

        var started = DateTime.UtcNow;
        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Logs_carry_no_prompt_or_reply_on_success_or_failure()
    {
        const string prompt = "unique-prompt-text-5512";
        const string reply = "unique-reply-text-9086";
        var provider = new FakeProvider { Reply = reply };
        var (okFactory, okRoot) = Build(new StubStore(), provider);
        using var _1 = okRoot;
        using var f1 = okFactory;
        using (var client = await SignedInAsync(okFactory))
        {
            using var ok = await PostAsync(client, PromptJson(prompt));
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var (badFactory, badRoot) = Build(new StubStore(), config: new() { ["Ollama:Url"] = TestPorts.ClosedUrl() });
        using var _2 = badRoot;
        using var f2 = badFactory;
        using (var client = await SignedInAsync(badFactory))
        {
            using var bad = await PostAsync(client, PromptJson(prompt));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, bad.StatusCode);
        }

        foreach (var logs in new[] { okRoot.Logs, badRoot.Logs })
        {
            Assert.Contains(logs.Entries, e => e.Template.StartsWith("AI chat", StringComparison.Ordinal));
            foreach (var text in new[] { prompt, reply })
            {
                Assert.DoesNotContain(logs.Entries, e =>
                    e.Message.Contains(text, StringComparison.Ordinal)
                    || e.Template.Contains(text, StringComparison.Ordinal)
                    || e.Values.Values.Any(v => v?.ToString()?.Contains(text, StringComparison.Ordinal) == true)
                    || e.Scopes.Any(s => s?.ToString()?.Contains(text, StringComparison.Ordinal) == true));
            }
        }
    }

    [Fact]
    public async Task A_call_writes_no_row_and_routes_through_the_database_store()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync(Ct);
        var connectionString = postgres.GetConnectionString();

        var provider = new FakeProvider();
        var (factory, root) = Build(provider: provider, config: new() { ["ConnectionStrings:Postgres"] = connectionString });
        using var _ = root;
        using var f = factory;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.Database.MigrateAsync(Ct);
        }

        await ExecuteAsync(connectionString,
            "INSERT INTO routing_rules (id, task_type, default_provider, default_model, cloud_allowed) " +
            "VALUES (gen_random_uuid(), 'Chat', 'ollama', 'qwen2.5:3b', false)");
        await ExecuteAsync(connectionString,
            "INSERT INTO model_capabilities (id, provider, model_name, capability, enabled) " +
            "VALUES (gen_random_uuid(), 'ollama', 'qwen2.5:3b', 'Chat', true)");
        var before = await RowCountsAsync(connectionString);

        using var client = await SignedInAsync(factory);
        using var response = await PostAsync(client, PromptJson("hello"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, provider.Calls);
        Assert.Equal(before, await RowCountsAsync(connectionString));
        Assert.Equal(["__EFMigrationsHistory", "model_capabilities", "routing_rules", "test_records"], before.Keys.Order().ToArray());
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<Dictionary<string, long>> RowCountsAsync(string connectionString)
    {
        var counts = new Dictionary<string, long>();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        var tables = new List<string>();
        await using (var list = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'", connection))
        await using (var reader = await list.ExecuteReaderAsync(Ct))
        {
            while (await reader.ReadAsync(Ct))
            {
                tables.Add(reader.GetString(0));
            }
        }

        foreach (var table in tables)
        {
            await using var count = new NpgsqlCommand($"SELECT count(*) FROM \"{table}\"", connection);
            counts[table] = (long)(await count.ExecuteScalarAsync(Ct))!;
        }

        return counts;
    }

    private sealed class HangingServer(WebApplication app, string url) : IAsyncDisposable
    {
        public string Url => url;

        public async ValueTask DisposeAsync() => await app.DisposeAsync();
    }

    private static async Task<HangingServer> StartHangingServerAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapPost("/api/chat", async (HttpContext context) =>
        {
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });
        await app.StartAsync(Ct);
        var url = app.Urls.Single();
        return new HangingServer(app, url);
    }
}
