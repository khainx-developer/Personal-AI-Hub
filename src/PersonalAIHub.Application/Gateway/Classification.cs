using PersonalAIHub.Domain.Gateway;

namespace PersonalAIHub.Application.Gateway;

public sealed record Classification(AiTaskType TaskType, ComplexityTier Tier, double Score);
