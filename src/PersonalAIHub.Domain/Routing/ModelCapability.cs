namespace PersonalAIHub.Domain.Routing;

public sealed class ModelCapability
{
    public ModelCapabilityId Id { get; set; }

    public string Provider { get; set; } = "";

    public string ModelName { get; set; } = "";

    public AiTaskType Capability { get; set; }

    public int? MaxContextTokens { get; set; }

    public decimal? CostPer1kInputTokens { get; set; }

    public decimal? CostPer1kOutputTokens { get; set; }

    public int? AvgLatencyMs { get; set; }

    public bool Enabled { get; set; } = true;
}
