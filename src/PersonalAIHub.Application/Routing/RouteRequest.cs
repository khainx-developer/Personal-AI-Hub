using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Application.Routing;

public sealed record RouteRequest(AiTaskType TaskType, DataClassification? Classification);
