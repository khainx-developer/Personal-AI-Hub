namespace PersonalAIHub.Infrastructure.Logging;

public sealed class LoggingFormatOptions
{
    public const string SectionName = "Logging:Json";

    /// <summary>False keeps plain text for local development; containers set it to true.</summary>
    public bool Enabled { get; set; }
}
