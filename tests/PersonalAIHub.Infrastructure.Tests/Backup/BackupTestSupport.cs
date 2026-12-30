using System.Diagnostics;
using System.Text;

namespace PersonalAIHub.Infrastructure.Tests.Backup;

public sealed record ProcessResult(int ExitCode, string Stdout, string Stderr)
{
    public string Combined => Stdout + Environment.NewLine + Stderr;
}

internal static class BackupTestSupport
{
    public static bool PowerShellAvailable { get; } = OperatingSystem.IsWindows() && File.Exists(PowerShellExe);

    public static string RepoRoot { get; } = FindRepoRoot();

    public static string BackupDir => Path.Combine(RepoRoot, "deploy", "backup");

    public static string ComposeFile => Path.Combine(RepoRoot, "deploy", "compose", "core.compose.yml");

    private static string PowerShellExe =>
        Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PersonalAIHub.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    public static ProcessResult Run(
        string file,
        IEnumerable<string> args,
        IReadOnlyDictionary<string, string>? env = null,
        string? workingDirectory = null)
    {
        var psi = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? RepoRoot,
        };
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        psi.Environment.Remove("POSTGRES_PASSWORD");
        psi.Environment.Remove("DOCUMENTS_DIR");
        if (env is not null)
        {
            foreach (var (key, value) in env)
            {
                psi.Environment[key] = value;
            }
        }

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (stdout) { stdout.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (stderr) { stderr.AppendLine(e.Data); } } };
        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(TimeSpan.FromMinutes(8)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{file} did not finish in time.");
        }

        process.WaitForExit();
        return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    public static ProcessResult RunScript(string scriptName, IEnumerable<string> args, IReadOnlyDictionary<string, string>? env = null) =>
        Run(
            PowerShellExe,
            new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(BackupDir, scriptName) }.Concat(args),
            env);

    /// <summary>Runs a PowerShell snippet with lib.ps1 dot-sourced.</summary>
    public static ProcessResult RunInline(string body, IReadOnlyDictionary<string, string>? env = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"pah-bktest-{Guid.NewGuid():N}.ps1");
        File.WriteAllText(path, $". '{Path.Combine(BackupDir, "lib.ps1")}'\r\n$ErrorActionPreference = 'Stop'\r\n{body}\r\n");
        try
        {
            return Run(PowerShellExe, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", path], env);
        }
        finally
        {
            File.Delete(path);
        }
    }

    public static string NewTempDir(string prefix = "pah-bktest")
    {
        var path = Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static string SetName(DateTime date) => date.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
}
