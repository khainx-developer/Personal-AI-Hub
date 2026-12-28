namespace PersonalAIHub.Infrastructure.Health;

public sealed class HealthOptions
{
    public const string SectionName = "Health";
    public const string ProbeTimeoutSetting = "Health:ProbeTimeout";

    public TimeSpan ProbeTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
