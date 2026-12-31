using PersonalAIHub.Application.Routing;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Tests.Routing;

public sealed class ModelRouterTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (ModelRouter Router, FakeStore Store) Build(FakeStore? store = null)
    {
        store ??= new FakeStore();
        return (new ModelRouter(new RoutingPolicy(), store), store);
    }

    private static void AddRoute(FakeStore store, AiTaskType type, string provider = "ollama", string model = "m1",
        bool enabled = true, bool cloudAllowed = false)
    {
        store.Rules[type] = new RoutingRule { TaskType = type, Provider = provider, ModelName = model, CloudAllowed = cloudAllowed };
        store.Capabilities.Add(new ModelCapability { Provider = provider, ModelName = model, Capability = type, Enabled = enabled });
    }

    [Fact]
    public void Classify_returns_the_caller_type_for_every_value()
    {
        var (router, _) = Build();

        foreach (var type in Enum.GetValues<AiTaskType>())
        {
            Assert.Equal(type, router.Classify(type));
            Assert.Equal(router.Classify(type), router.Classify(type));
        }
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public async Task Every_task_type_takes_the_same_path(AiTaskType type)
    {
        var (router, store) = Build();
        AddRoute(store, type);

        var result = await router.RouteAsync(new RouteRequest(type, null), Ct);

        var routed = Assert.IsType<RouteResult.Routed>(result);
        Assert.Equal(new("ollama", "m1", type, routed.Decision.PolicyReason), routed.Decision);
    }

    public static TheoryData<AiTaskType> AllTypes() => new(Enum.GetValues<AiTaskType>());

    [Fact]
    public async Task Happy_path_returns_one_decision_with_a_reason()
    {
        var (router, store) = Build();
        AddRoute(store, AiTaskType.Chat);

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct);

        var routed = Assert.IsType<RouteResult.Routed>(result);
        Assert.Equal("ollama", routed.Decision.Provider);
        Assert.Equal("m1", routed.Decision.Model);
        Assert.False(string.IsNullOrWhiteSpace(routed.Decision.PolicyReason));
    }

    [Fact]
    public async Task No_rule_gives_no_route()
    {
        var (router, _) = Build();

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct);

        var none = Assert.IsType<RouteResult.NoRoute>(result);
        Assert.False(string.IsNullOrWhiteSpace(none.Reason));
    }

    [Fact]
    public async Task Rule_without_a_model_gives_no_route()
    {
        var (router, store) = Build();
        store.Rules[AiTaskType.Chat] = new RoutingRule { TaskType = AiTaskType.Chat, Provider = "ollama", ModelName = null };

        Assert.IsType<RouteResult.NoRoute>(await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct));
    }

    [Fact]
    public async Task Missing_capability_gives_no_route()
    {
        var (router, store) = Build();
        store.Rules[AiTaskType.Chat] = new RoutingRule { TaskType = AiTaskType.Chat, Provider = "ollama", ModelName = "m1" };

        Assert.IsType<RouteResult.NoRoute>(await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct));
    }

    [Fact]
    public async Task Disabled_capability_gives_no_route_and_no_other_model_is_tried()
    {
        var (router, store) = Build();
        AddRoute(store, AiTaskType.Chat, model: "A", enabled: false);
        store.Capabilities.Add(new ModelCapability { Provider = "ollama", ModelName = "B", Capability = AiTaskType.Chat, Enabled = true });

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, null), Ct);

        Assert.IsType<RouteResult.NoRoute>(result);
        Assert.Equal([("ollama", "A", AiTaskType.Chat)], store.CapabilityLookups);
    }

    [Fact]
    public void Routed_result_holds_a_single_decision()
    {
        var properties = typeof(RouteResult.Routed).GetProperties().Where(p => p.DeclaringType == typeof(RouteResult.Routed));

        var only = Assert.Single(properties);
        Assert.Equal(typeof(RoutingDecision), only.PropertyType);
    }

    [Theory]
    [InlineData(DataClassification.Sensitive)]
    [InlineData(null)]
    public async Task Cloud_rule_is_not_reached_when_policy_denies(DataClassification? classification)
    {
        var (router, store) = Build();
        AddRoute(store, AiTaskType.Chat, provider: "cloud-x", cloudAllowed: classification is not null);

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, classification), Ct);

        Assert.IsType<RouteResult.NoRoute>(result);
    }

    [Fact]
    public async Task Sensitive_document_analysis_never_routes_to_cloud()
    {
        var (router, store) = Build();
        AddRoute(store, AiTaskType.SensitiveDocumentAnalysis, provider: "cloud-x", cloudAllowed: true);

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.SensitiveDocumentAnalysis, DataClassification.Private), Ct);

        Assert.IsType<RouteResult.NoRoute>(result);
    }

    [Fact]
    public async Task Sensitive_content_still_routes_to_the_local_provider()
    {
        var (router, store) = Build();
        AddRoute(store, AiTaskType.Chat, cloudAllowed: true);

        var result = await router.RouteAsync(new RouteRequest(AiTaskType.Chat, DataClassification.Sensitive), Ct);

        Assert.IsType<RouteResult.Routed>(result);
    }

    [Fact]
    public void Application_and_domain_reference_no_http_client_or_provider_sdk()
    {
        var referenced = new[] { typeof(ModelRouter).Assembly, typeof(RoutingRule).Assembly }
            .SelectMany(a => a.GetReferencedAssemblies())
            .Select(a => a.Name ?? "")
            .ToList();

        Assert.DoesNotContain(referenced, n =>
            n.StartsWith("System.Net.Http", StringComparison.Ordinal)
            || n.Contains("Ollama", StringComparison.OrdinalIgnoreCase)
            || n.Contains("OpenAI", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Anthropic", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeStore : IRoutingRuleStore
    {
        public Dictionary<AiTaskType, RoutingRule> Rules { get; } = [];

        public List<ModelCapability> Capabilities { get; } = [];

        public List<(string, string, AiTaskType)> CapabilityLookups { get; } = [];

        public Task<RoutingRule?> FindRuleAsync(AiTaskType taskType, CancellationToken ct) =>
            Task.FromResult(Rules.GetValueOrDefault(taskType));

        public Task<ModelCapability?> FindCapabilityAsync(string provider, string model, AiTaskType capability, CancellationToken ct)
        {
            CapabilityLookups.Add((provider, model, capability));
            return Task.FromResult(Capabilities.FirstOrDefault(c =>
                c.Provider == provider && c.ModelName == model && c.Capability == capability));
        }
    }
}
