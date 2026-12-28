using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Gateway;

/// <summary>Single-hop router: picks the one model named by the stored rule, or throws. It never falls back.</summary>
public sealed class ModelRouter(ITaskClassifier classifier, IRoutingRuleStore store)
{
    public async Task<RoutingDecision> RouteAsync(AiRequestContext context, CancellationToken ct)
    {
        var classification = classifier.Classify(context);
        var type = classification.TaskType;

        var rule = await store.GetRuleAsync(type, ct);
        if (rule is null)
        {
            throw new NoRouteException(type, NoRouteReason.NoRule);
        }

        if (!rule.Enabled)
        {
            throw new NoRouteException(type, NoRouteReason.RuleDisabled);
        }

        // Before any capability lookup, so a cloud row is never returned. Cloud routes need the policy engine first.
        if (!LocalProviders.IsLocal(rule.Provider))
        {
            throw new NoRouteException(type, NoRouteReason.ProviderNotLocal);
        }

        var rows = await store.GetCapabilitiesAsync(rule.Provider, rule.ModelName, ct);
        if (rows.Count == 0)
        {
            throw new NoRouteException(type, NoRouteReason.ModelNotFound);
        }

        var enabled = rows.Where(r => r.Enabled).ToList();
        if (enabled.Count == 0)
        {
            throw new NoRouteException(type, NoRouteReason.ModelDisabled);
        }

        var required = TaskCapabilityMap.RequiredFor(type);
        if (!enabled.Any(r => r.Capability == required))
        {
            throw new NoRouteException(type, NoRouteReason.MissingCapability);
        }

        return new RoutingDecision(type, classification.Tier, rule.Provider, rule.ModelName);
    }
}
