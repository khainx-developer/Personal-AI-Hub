namespace PersonalAIHub.Api.Tests.Ai;

public sealed class AiBoundaryTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PersonalAIHub.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("PersonalAIHub.slnx not found above the test output.");
    }

    private static IEnumerable<string> SourceFiles(string project) =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", project), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    [Theory]
    [InlineData("PersonalAIHub.Api")]
    [InlineData("PersonalAIHub.Application")]
    public void Api_and_application_do_not_reference_the_adapter_or_the_ollama_url(string project)
    {
        string[] forbidden =
        [
            "OllamaChatProvider", "OllamaChatOptions", "OllamaChatLimits", "OllamaOptions",
            "Ollama:Url", "11434", "/api/chat",
        ];

        var hits = SourceFiles(project)
            .Where(f => forbidden.Any(t => File.ReadAllText(f).Contains(t, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void Only_the_adapter_calls_the_chat_path_and_only_it_and_the_health_check_call_the_ollama_url()
    {
        var files = SourceFiles("PersonalAIHub.Infrastructure")
            .Concat(SourceFiles("PersonalAIHub.Worker"))
            .Concat(SourceFiles("PersonalAIHub.Migrator"))
            .ToList();
        Assert.NotEmpty(files);

        var chatPath = files.Where(f => File.ReadAllText(f).Contains("/api/chat", StringComparison.Ordinal))
            .Select(Path.GetFileName).ToList();
        Assert.Equal(["OllamaChatProvider.cs"], chatPath);

        // Health/OllamaHealthCheck.cs is allow-listed by name: it probes /api/version only.
        var allowed = new[] { "OllamaChatProvider.cs", "OllamaHealthCheck.cs", "OllamaOptions.cs", "AiServiceCollectionExtensions.cs", "DependencyHealthChecksExtensions.cs" };
        var urlUsers = files.Where(f => File.ReadAllText(f).Contains("OllamaOptions", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Where(n => !allowed.Contains(n))
            .ToList();
        Assert.Empty(urlUsers);
    }
}
