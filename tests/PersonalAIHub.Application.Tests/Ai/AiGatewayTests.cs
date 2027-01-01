using PersonalAIHub.Application.Ai;
using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Tests.Ai;

public sealed class AiGatewayTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Limits : IChatLimits
    {
        public int MaxPromptChars { get; init; } = 8000;

        public int MaxOutputChars { get; init; } = 4000;
    }

    private sealed class Store : IRoutingRuleStore
    {
        public List<AiTaskType> RuleLookups { get; } = [];

        public RoutingRule? Rule { get; set; }

        public ModelCapability? Capability { get; set; }

        public Task<RoutingRule?> FindRuleAsync(AiTaskType taskType, CancellationToken ct)
        {
            RuleLookups.Add(taskType);
            return Task.FromResult(Rule);
        }

        public Task<ModelCapability?> FindCapabilityAsync(string provider, string model, AiTaskType capability, CancellationToken ct) =>
            Task.FromResult(Capability);
    }

    private sealed class FakeProvider(string name = "ollama") : IChatProvider
    {
        public string Name => name;

        public int Calls { get; private set; }

        public string? Model { get; private set; }

        public CancellationToken Token { get; private set; }

        public Func<string> Reply { get; set; } = () => "hi";

        public ChatProviderException? Throw { get; set; }

        public Task<ChatCompletion> CompleteAsync(string model, string prompt, CancellationToken ct)
        {
            Calls++;
            Model = model;
            Token = ct;
            return Throw is null ? Task.FromResult(new ChatCompletion(Reply())) : Task.FromException<ChatCompletion>(Throw);
        }
    }

    private static Store SeededStore(string provider = "ollama", bool cloudAllowed = false, bool enabled = true) => new()
    {
        Rule = new RoutingRule { TaskType = AiTaskType.Chat, Provider = provider, ModelName = "qwen2.5:3b", CloudAllowed = cloudAllowed },
        Capability = new ModelCapability { Provider = provider, ModelName = "qwen2.5:3b", Capability = AiTaskType.Chat, Enabled = enabled },
    };

    private static AiGateway Gateway(Store store, FakeProvider provider, Limits? limits = null) =>
        new(new ModelRouter(new RoutingPolicy(), store), [provider], limits ?? new Limits());

    [Fact]
    public async Task Routes_the_chat_task_and_returns_the_reply()
    {
        var store = SeededStore();
        var provider = new FakeProvider();

        var result = await Gateway(store, provider).ChatAsync("hello", Ct);

        var replied = Assert.IsType<Replied>(result);
        Assert.Equal(new Replied("hi", "ollama", "qwen2.5:3b", false), replied);
        Assert.Equal([AiTaskType.Chat], store.RuleLookups);
        Assert.Equal("qwen2.5:3b", provider.Model);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t\n")]
    public async Task Empty_prompt_is_invalid_and_calls_nothing(string? prompt)
    {
        var store = SeededStore();
        var provider = new FakeProvider();

        var result = await Gateway(store, provider).ChatAsync(prompt, Ct);

        Assert.IsType<InvalidPrompt>(result);
        Assert.Equal(0, provider.Calls);
        Assert.Empty(store.RuleLookups);
    }

    [Fact]
    public async Task Prompt_limit_is_inclusive()
    {
        var provider = new FakeProvider();
        var gateway = Gateway(SeededStore(), provider);

        var atLimit = await gateway.ChatAsync(new string('a', 8000), Ct);
        var over = await gateway.ChatAsync(new string('a', 8001), Ct);

        Assert.IsType<Replied>(atLimit);
        Assert.IsType<InvalidPrompt>(over);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task No_rule_gives_no_route_with_the_router_reason_and_no_provider_call()
    {
        var provider = new FakeProvider();

        var result = await Gateway(new Store(), provider).ChatAsync("hello", Ct);

        var noRoute = Assert.IsType<NoRoute>(result);
        Assert.False(string.IsNullOrWhiteSpace(noRoute.Reason));
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Disabled_capability_gives_no_route()
    {
        var provider = new FakeProvider();

        var result = await Gateway(SeededStore(enabled: false), provider).ChatAsync("hello", Ct);

        Assert.IsType<NoRoute>(result);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Non_local_rule_with_cloud_not_allowed_is_refused_and_no_adapter_runs()
    {
        var local = new FakeProvider();
        var other = new FakeProvider("other");
        var gateway = new AiGateway(
            new ModelRouter(new RoutingPolicy(), SeededStore(provider: "other", cloudAllowed: false)),
            [local, other], new Limits());

        var result = await gateway.ChatAsync("hello", Ct);

        var noRoute = Assert.IsType<NoRoute>(result);
        Assert.Contains("Policy denies cloud use", noRoute.Reason, StringComparison.Ordinal);
        Assert.Equal(0, local.Calls);
        Assert.Equal(0, other.Calls);
    }

    [Fact]
    public async Task Long_reply_is_cut_and_flagged()
    {
        var provider = new FakeProvider { Reply = () => new string('x', 4001) };

        var result = await Gateway(SeededStore(), provider).ChatAsync("hello", Ct);

        var replied = Assert.IsType<Replied>(result);
        Assert.Equal(4000, replied.Reply.Length);
        Assert.True(replied.Truncated);
    }

    [Fact]
    public async Task Reply_at_the_limit_is_not_flagged()
    {
        var provider = new FakeProvider { Reply = () => new string('x', 4000) };

        var result = await Gateway(SeededStore(), provider).ChatAsync("hello", Ct);

        var replied = Assert.IsType<Replied>(result);
        Assert.Equal(4000, replied.Reply.Length);
        Assert.False(replied.Truncated);
    }

    [Theory]
    [InlineData(ChatFailureKind.Unavailable)]
    [InlineData(ChatFailureKind.Timeout)]
    [InlineData(ChatFailureKind.BadResponse)]
    public async Task Provider_failure_becomes_failed_with_the_kind(ChatFailureKind kind)
    {
        var provider = new FakeProvider { Throw = new ChatProviderException(kind, "boom") };

        var result = await Gateway(SeededStore(), provider).ChatAsync("hello", Ct);

        Assert.Equal(new Failed(kind, "ollama", "qwen2.5:3b"), result);
    }

    [Fact]
    public async Task Caller_token_reaches_the_provider()
    {
        using var cts = new CancellationTokenSource();
        var provider = new FakeProvider();

        await Gateway(SeededStore(), provider).ChatAsync("hello", cts.Token);

        Assert.Equal(cts.Token, provider.Token);
    }

    [Fact]
    public async Task Cancellation_from_the_provider_propagates()
    {
        var gateway = new AiGateway(
            new ModelRouter(new RoutingPolicy(), SeededStore()), [new CancellingProvider()], new Limits());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => gateway.ChatAsync("hello", Ct));
    }

    private sealed class CancellingProvider : IChatProvider
    {
        public string Name => "ollama";

        public Task<ChatCompletion> CompleteAsync(string model, string prompt, CancellationToken ct) =>
            throw new OperationCanceledException();
    }
}
