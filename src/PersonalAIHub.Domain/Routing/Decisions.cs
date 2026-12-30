namespace PersonalAIHub.Domain.Routing;

public sealed record RoutingDecision(string Provider, string Model, AiTaskType TaskType, string PolicyReason);

public sealed record PolicyDecision(bool CloudAllowed, DataClassification EffectiveClassification, string Reason);

public abstract record RouteResult
{
    public sealed record Routed(RoutingDecision Decision) : RouteResult;

    public sealed record NoRoute(string Reason) : RouteResult;
}
