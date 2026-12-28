namespace PersonalAIHub.Infrastructure.Health;

public sealed class QdrantOptions
{
    public const string SectionName = "Qdrant";
    public const string UrlSetting = "Qdrant:Url";

    /// <summary>Empty means not configured; otherwise an absolute http or https URI.</summary>
    public string? Url { get; set; }
}
