using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Tests.Gateway;

public class ModelRouterTests
{
    public static TheoryData<AiTaskType> AllTypes() => new(Enum.GetValues<AiTaskType>());

    private static Task<RoutingDecision> Route(FakeRoutingRuleStore store, AiTaskType type) =>
        GatewayTestSupport.Router(store).RouteAsync(new AiRequestContext(type), CancellationToken.None);

    private static async Task<NoRouteException> RouteFails(FakeRoutingRuleStore store, AiTaskType type) =>
        await Assert.ThrowsAsync<NoRouteException>(() => Route(store, type));

    [Fact]
    public async Task Returns_one_decision_with_stored_provider_and_model()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Chat, model: "placeholder-chat");

        var decision = await Route(store, AiTaskType.Chat);

        Assert.Equal(new RoutingDecision(AiTaskType.Chat, ComplexityTier.Low, "ollama", "placeholder-chat"), decision);
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public async Task Every_task_type_routes_through_the_same_method(AiTaskType type)
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(type, model: $"placeholder-{type}");

        var decision = await Route(store, type);

        Assert.Equal(type, decision.TaskType);
        Assert.Equal($"placeholder-{type}", decision.Model);
    }

    [Fact]
    public async Task Speech_types_route_to_their_own_rows()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.SpeechToText, model: "placeholder-stt");
        store.Seed(AiTaskType.TextToSpeech, model: "placeholder-tts");

        Assert.Equal("placeholder-stt", (await Route(store, AiTaskType.SpeechToText)).Model);
        Assert.Equal("placeholder-tts", (await Route(store, AiTaskType.TextToSpeech)).Model);
    }

    [Fact]
    public async Task No_rule_is_a_no_route_error_and_picks_no_default()
    {
        var ex = await RouteFails(new FakeRoutingRuleStore(), AiTaskType.Chat);
        Assert.Equal(NoRouteReason.NoRule, ex.Reason);
        Assert.Equal(AiTaskType.Chat, ex.TaskType);
    }

    [Fact]
    public async Task Disabled_rule_is_no_route()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Chat, ruleEnabled: false);
        Assert.Equal(NoRouteReason.RuleDisabled, (await RouteFails(store, AiTaskType.Chat)).Reason);
    }

    [Fact]
    public async Task Disabled_model_is_no_route_and_another_model_is_not_chosen()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Chat, model: "placeholder-a", modelEnabled: false);
        // An enabled, capable alternative exists but the rule does not name it.
        store.Capabilities.Add(new ModelCapabilityRow("ollama", "placeholder-b", ModelCapability.TextGeneration, null, null, true));

        Assert.Equal(NoRouteReason.ModelDisabled, (await RouteFails(store, AiTaskType.Chat)).Reason);
    }

    [Fact]
    public async Task Unknown_model_is_no_route()
    {
        var store = new FakeRoutingRuleStore();
        store.Rules[AiTaskType.Chat] = new RoutingRule(AiTaskType.Chat, "ollama", "placeholder-missing", true);
        Assert.Equal(NoRouteReason.ModelNotFound, (await RouteFails(store, AiTaskType.Chat)).Reason);
    }

    [Fact]
    public async Task Missing_capability_is_no_route()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Embedding, capability: ModelCapability.TextGeneration);
        Assert.Equal(NoRouteReason.MissingCapability, (await RouteFails(store, AiTaskType.Embedding)).Reason);
    }

    [Fact]
    public async Task Disabled_capable_row_does_not_satisfy_an_enabled_other_row()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Embedding, modelEnabled: false);
        store.Capabilities.Add(new ModelCapabilityRow("ollama", "placeholder-model", ModelCapability.TextGeneration, null, null, true));
        Assert.Equal(NoRouteReason.MissingCapability, (await RouteFails(store, AiTaskType.Embedding)).Reason);
    }

    [Theory]
    [InlineData("openai")]
    [InlineData("anthropic")]
    public async Task Cloud_provider_is_never_returned(string provider)
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Chat, provider: provider);
        Assert.Equal(NoRouteReason.ProviderNotLocal, (await RouteFails(store, AiTaskType.Chat)).Reason);
    }

    [Fact]
    public async Task Provider_match_is_case_insensitive()
    {
        var store = new FakeRoutingRuleStore();
        store.Seed(AiTaskType.Chat, provider: "OLLAMA");
        Assert.Equal("OLLAMA", (await Route(store, AiTaskType.Chat)).Provider);
    }

    [Fact]
    public async Task Undefined_task_type_is_rejected_before_any_lookup()
    {
        var store = new FakeRoutingRuleStore();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Route(store, (AiTaskType)9999));
    }
}
