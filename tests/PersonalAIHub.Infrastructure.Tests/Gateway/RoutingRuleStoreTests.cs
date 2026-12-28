using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;
using PersonalAIHub.Infrastructure.Gateway;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Tests.Gateway;

[Collection(PostgresCollection.Name)]
public class RoutingRuleStoreTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = postgres.CreateContext();
        await db.Database.ExecuteSqlRawAsync("truncate table routing_rules, model_capabilities", Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static RoutingRuleEntity Rule(AiTaskType type, string provider = "ollama", string model = "placeholder-model", bool enabled = true) =>
        new() { Id = Guid.NewGuid(), TaskType = type.ToString(), Provider = provider, ModelName = model, Enabled = enabled, UpdatedAt = DateTimeOffset.UnixEpoch };

    private static ModelCapabilityEntity Cap(string capability, string model = "placeholder-model", bool enabled = true) =>
        new() { Id = Guid.NewGuid(), Provider = "ollama", ModelName = model, Capability = capability, MaxContextTokens = 4096, AvgLatencyMs = 250, Enabled = enabled };

    [Fact]
    public async Task Store_returns_the_stored_values()
    {
        await using var db = postgres.CreateContext();
        db.RoutingRules.Add(Rule(AiTaskType.SpeechToText, model: "placeholder-stt"));
        db.ModelCapabilities.AddRange(Cap("Transcription", "placeholder-stt"), Cap("FutureCapability", "placeholder-stt"));
        await db.SaveChangesAsync(Ct);

        var store = new RoutingRuleStore(db);
        var rule = await store.GetRuleAsync(AiTaskType.SpeechToText, Ct);
        var caps = await store.GetCapabilitiesAsync("ollama", "placeholder-stt", Ct);

        Assert.Equal(new RoutingRule(AiTaskType.SpeechToText, "ollama", "placeholder-stt", true), rule);
        // The unknown capability name is skipped rather than failing the lookup.
        Assert.Equal([new ModelCapabilityRow("ollama", "placeholder-stt", ModelCapability.Transcription, 4096, 250, true)], caps);
        Assert.Null(await store.GetRuleAsync(AiTaskType.Chat, Ct));
    }

    [Fact]
    public async Task Second_rule_for_the_same_task_type_violates_the_unique_index()
    {
        await using var db = postgres.CreateContext();
        db.RoutingRules.Add(Rule(AiTaskType.Chat));
        await db.SaveChangesAsync(Ct);

        await using var other = postgres.CreateContext();
        other.RoutingRules.Add(Rule(AiTaskType.Chat, model: "placeholder-other"));
        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Duplicate_capability_row_violates_the_unique_index()
    {
        await using var db = postgres.CreateContext();
        db.ModelCapabilities.Add(Cap("TextGeneration"));
        await db.SaveChangesAsync(Ct);

        await using var other = postgres.CreateContext();
        other.ModelCapabilities.Add(Cap("TextGeneration"));
        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Router_end_to_end_with_real_store()
    {
        await using var db = postgres.CreateContext();
        db.RoutingRules.Add(Rule(AiTaskType.Chat, model: "placeholder-chat"));
        db.ModelCapabilities.Add(Cap("TextGeneration", "placeholder-chat"));
        await db.SaveChangesAsync(Ct);

        var decision = await Router(db).RouteAsync(new AiRequestContext(AiTaskType.Chat), Ct);

        Assert.Equal("ollama", decision.Provider);
        Assert.Equal("placeholder-chat", decision.Model);
    }

    [Fact]
    public async Task Empty_tables_give_no_route()
    {
        await using var db = postgres.CreateContext();
        var ex = await Assert.ThrowsAsync<NoRouteException>(
            () => Router(db).RouteAsync(new AiRequestContext(AiTaskType.Chat), Ct));
        Assert.Equal(NoRouteReason.NoRule, ex.Reason);
    }

    private static ModelRouter Router(AppDbContext db)
    {
        var services = new ServiceCollection();
        services.AddGatewayRouting();
        services.AddSingleton<IRoutingRuleStore>(new RoutingRuleStore(db));
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ModelRouter>();
    }
}
