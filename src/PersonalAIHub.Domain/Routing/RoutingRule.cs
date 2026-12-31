namespace PersonalAIHub.Domain.Routing;

public sealed class RoutingRule
{
    public RoutingRuleId Id { get; set; }

    public AiTaskType TaskType { get; set; }

    public string Provider { get; set; } = "";

    // Nullable per design section 8.1: a rule without a model routes nowhere.
    public string? ModelName { get; set; }

    public bool CloudAllowed { get; set; } = false;

    // JSON text, reserved for complexity scoring; unused by the skeleton.
    public string? ComplexityThresholdOverride { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
