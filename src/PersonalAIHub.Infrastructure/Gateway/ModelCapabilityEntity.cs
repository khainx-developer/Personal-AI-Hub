namespace PersonalAIHub.Infrastructure.Gateway;

internal sealed class ModelCapabilityEntity
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = "";
    public string ModelName { get; set; } = "";
    public string Capability { get; set; } = "";
    public int? MaxContextTokens { get; set; }
    public int? AvgLatencyMs { get; set; }
    public bool Enabled { get; set; }
}
