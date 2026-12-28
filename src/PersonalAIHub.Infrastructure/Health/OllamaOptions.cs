namespace PersonalAIHub.Infrastructure.Health;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";
    public const string UrlSetting = "Ollama:Url";

    /// <summary>Empty means not configured; otherwise an absolute http or https URI.</summary>
    public string? Url { get; set; }
}
