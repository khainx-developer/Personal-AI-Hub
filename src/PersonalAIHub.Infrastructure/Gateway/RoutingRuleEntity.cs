namespace PersonalAIHub.Infrastructure.Gateway;

internal sealed class RoutingRuleEntity
{
    public Guid Id { get; set; }
    public string TaskType { get; set; } = "";
    public string Provider { get; set; } = "";
    public string ModelName { get; set; } = "";
    public bool Enabled { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
