namespace PersonalAIHub.Application.Ai;

public interface IChatProvider
{
    string Name { get; }

    Task<ChatCompletion> CompleteAsync(string model, string prompt, CancellationToken ct);
}

public sealed record ChatCompletion(string Text);

public enum ChatFailureKind
{
    Unavailable,
    Timeout,
    BadResponse,
}

public sealed class ChatProviderException(ChatFailureKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ChatFailureKind Kind { get; } = kind;
}

public interface IChatLimits
{
    int MaxPromptChars { get; }

    int MaxOutputChars { get; }
}
