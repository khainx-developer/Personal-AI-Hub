using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Gateway;

public interface IRoutingRuleStore
{
    Task<RoutingRule?> GetRuleAsync(AiTaskType taskType, CancellationToken ct);

    Task<IReadOnlyList<ModelCapabilityRow>> GetCapabilitiesAsync(string provider, string modelName, CancellationToken ct);
}
