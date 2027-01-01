using System.ComponentModel;
using System.Text.Json;
using PersonalAIHub.Infrastructure.Tests.Backup;

namespace PersonalAIHub.Infrastructure.Tests.Deploy;

internal sealed class ComposeUnavailableException(string message) : Exception(message);

internal static class ComposeRenderer
{
    // Placeholders only: rendering needs the variables set (the `:?` guard), not real credentials.
    private static readonly Dictionary<string, string> DummyEnv = new()
    {
        ["POSTGRES_USER"] = "placeholder_user",
        ["POSTGRES_DB"] = "placeholder_db",
        ["POSTGRES_PASSWORD"] = "placeholder_password",
    };

    public static JsonDocument Render(bool withOverride)
    {
        var composeDir = Path.Combine(BackupTestSupport.RepoRoot, "deploy", "compose");
        var args = new List<string> { "compose", "-f", Path.Combine(composeDir, "core.compose.yml") };
        if (withOverride)
        {
            args.AddRange(["-f", Path.Combine(composeDir, "dev.ollama-port.compose.yml")]);
        }

        args.AddRange(["config", "--format", "json"]);

        ProcessResult result;
        try
        {
            result = BackupTestSupport.Run("docker", args, DummyEnv);
        }
        catch (Win32Exception ex)
        {
            throw new ComposeUnavailableException($"could not run: docker is not available ({ex.Message})");
        }

        if (result.ExitCode != 0)
        {
            throw new ComposeUnavailableException($"could not run: docker compose config exited {result.ExitCode}: {result.Stderr}");
        }

        return JsonDocument.Parse(result.Stdout);
    }
}
