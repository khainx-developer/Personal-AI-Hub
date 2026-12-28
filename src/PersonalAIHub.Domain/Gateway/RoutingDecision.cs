namespace PersonalAIHub.Domain.Gateway;

// Deliberately has no fallback or alternate-model member: the router is single-hop.
public sealed record RoutingDecision(AiTaskType TaskType, ComplexityTier Tier, string Provider, string Model);
