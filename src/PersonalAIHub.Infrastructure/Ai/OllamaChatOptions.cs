namespace PersonalAIHub.Infrastructure.Ai;

// Shares the "Ollama" section with the URL setting; these are the chat-only limits.
internal sealed class OllamaChatOptions
{
    public const string MaxPromptCharsSetting = "Ollama:MaxPromptChars";
    public const string MaxOutputCharsSetting = "Ollama:MaxOutputChars";
    public const string RequestTimeoutSetting = "Ollama:RequestTimeout";

    public int MaxPromptChars { get; set; } = 8000;

    public int MaxOutputChars { get; set; } = 4000;

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(120);
}
