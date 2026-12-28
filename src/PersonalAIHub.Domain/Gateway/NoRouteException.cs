namespace PersonalAIHub.Domain.Gateway;

public sealed class NoRouteException(AiTaskType taskType, NoRouteReason reason)
    : Exception($"No route for task type {taskType}: {reason}.")
{
    public AiTaskType TaskType { get; } = taskType;

    public NoRouteReason Reason { get; } = reason;
}
