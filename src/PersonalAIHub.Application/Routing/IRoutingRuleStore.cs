using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Routing;

public interface IRoutingRuleStore
{
    Task<RoutingRule?> FindRuleAsync(AiTaskType taskType, CancellationToken ct);

    Task<ModelCapability?> FindCapabilityAsync(string provider, string model, AiTaskType capability, CancellationToken ct);
}
