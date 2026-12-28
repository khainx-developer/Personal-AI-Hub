namespace PersonalAIHub.Domain.Gateway;

public sealed record RoutingRule(AiTaskType TaskType, string Provider, string ModelName, bool Enabled);
