namespace PersonalAIHub.Domain.Gateway;

public sealed record ModelCapabilityRow(
    string Provider,
    string ModelName,
    ModelCapability Capability,
    int? MaxContextTokens,
    int? AvgLatencyMs,
    bool Enabled);
