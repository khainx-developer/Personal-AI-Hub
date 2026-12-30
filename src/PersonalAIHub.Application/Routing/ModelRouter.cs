using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Routing;

// Single-hop: one rule, one capability check, one result. There is no fallback list.
public sealed class ModelRouter(IRoutingPolicy policy, IRoutingRuleStore store)
{
    public const string LocalProvider = "ollama";

    public AiTaskType Classify(AiTaskType callerSuppliedType) => callerSuppliedType;

    public async Task<RouteResult> RouteAsync(RouteRequest request, CancellationToken ct)
    {
        var taskType = Classify(request.TaskType);

        var rule = await store.FindRuleAsync(taskType, ct);
        if (rule is null || string.IsNullOrWhiteSpace(rule.ModelName))
        {
            return new RouteResult.NoRoute("No routing rule with a model exists for this task type.");
        }

        var decision = policy.Evaluate(taskType, request.Classification, rule.CloudAllowed);

        var capability = await store.FindCapabilityAsync(rule.Provider, rule.ModelName, taskType, ct);
        if (capability is not { Enabled: true })
        {
            return new RouteResult.NoRoute("The rule's model has no enabled capability for this task type.");
        }

        if (!decision.CloudAllowed && !string.Equals(rule.Provider, LocalProvider, StringComparison.Ordinal))
        {
            return new RouteResult.NoRoute($"Policy denies cloud use: {decision.Reason}");
        }

        return new RouteResult.Routed(new RoutingDecision(rule.Provider, rule.ModelName, taskType, decision.Reason));
    }
}
