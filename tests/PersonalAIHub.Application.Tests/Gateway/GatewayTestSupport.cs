using Microsoft.Extensions.Options;
using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Tests.Gateway;

internal sealed class FakeRoutingRuleStore : IRoutingRuleStore
{
    public Dictionary<AiTaskType, RoutingRule> Rules { get; } = [];
    public List<ModelCapabilityRow> Capabilities { get; } = [];

    public Task<RoutingRule?> GetRuleAsync(AiTaskType taskType, CancellationToken ct) =>
        Task.FromResult(Rules.GetValueOrDefault(taskType));

    public Task<IReadOnlyList<ModelCapabilityRow>> GetCapabilitiesAsync(string provider, string modelName, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ModelCapabilityRow>>(
            Capabilities.Where(c => c.Provider == provider && c.ModelName == modelName).ToList());

    public void Seed(AiTaskType type, string provider = "ollama", string model = "placeholder-model",
        bool ruleEnabled = true, bool modelEnabled = true, ModelCapability? capability = null)
    {
        Rules[type] = new RoutingRule(type, provider, model, ruleEnabled);
        Capabilities.Add(new ModelCapabilityRow(
            provider, model, capability ?? TaskCapabilityMap.RequiredFor(type), null, null, modelEnabled));
    }
}

internal static class GatewayTestSupport
{
    public static IOptions<ComplexityScorerOptions> DefaultOptions() => Options.Create(new ComplexityScorerOptions());

    public static ModelRouter Router(FakeRoutingRuleStore store) =>
        new(new TaskClassifier(new HeuristicComplexityScorer(DefaultOptions()), DefaultOptions()), store);
}
