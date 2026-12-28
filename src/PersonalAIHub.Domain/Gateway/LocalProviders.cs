namespace PersonalAIHub.Domain.Gateway;

public static class LocalProviders
{
    // Allowlist, not a cloud denylist: an unknown provider name is never routable.
    private const string Ollama = "ollama";

    public static bool IsLocal(string provider) =>
        string.Equals(provider, Ollama, StringComparison.OrdinalIgnoreCase);
}
