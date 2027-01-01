using System.Text.Json.Nodes;

namespace PersonalAIHub.Infrastructure.Tests.Backup;

public sealed record IsolationSnapshot(string LiveContainers, string VolumeIdentity);

/// <summary>
/// A throwaway Compose project (own name, own volumes) with PostgreSQL and Qdrant, plus two backup sets
/// taken from it. Testcontainers is deferred, so Docker-backed tests skip themselves when Docker is missing.
/// </summary>
public sealed class BackupStackFixture : IAsyncLifetime
{
    public const string Password = "placeholder-pw-0000";
    public const int QdrantPoints = 5;

    private readonly string _project = $"pah-bktest-{Guid.NewGuid():N}"[..20];
    private string _root = "";

    public string SkipReason { get; private set; } = "";

    public IReadOnlyDictionary<string, string> Env { get; private set; } = new Dictionary<string, string>();

    public string DocumentsDir { get; private set; } = "";

    public string BackupRoot { get; private set; } = "";

    public ProcessResult PlainBackup { get; private set; } = new(-1, "", "");

    public ProcessResult QdrantBackup { get; private set; } = new(-1, "", "");

    public string PlainSet { get; private set; } = "";

    public string QdrantSet { get; private set; } = "";

    public string GitStatusBefore { get; private set; } = "";

    public string GitStatusAfter { get; private set; } = "";

    public ProcessResult GoodCheck { get; private set; } = new(-1, "", "");

    public IsolationSnapshot IsolationBefore { get; private set; } = new("", "");

    public IsolationSnapshot IsolationAfter { get; private set; } = new("", "");

    public string Leftovers { get; private set; } = "";

    public ValueTask InitializeAsync()
    {
        if (!BackupTestSupport.PowerShellAvailable)
        {
            SkipReason = "Windows PowerShell is not available.";
            return ValueTask.CompletedTask;
        }

        if (BackupTestSupport.Run("docker", ["info"]).ExitCode != 0)
        {
            SkipReason = "Docker is not available.";
            return ValueTask.CompletedTask;
        }

        _root = BackupTestSupport.NewTempDir();
        DocumentsDir = Path.Combine(_root, "documents");
        BackupRoot = Path.Combine(_root, "backups");
        Directory.CreateDirectory(DocumentsDir);
        for (var i = 1; i <= 3; i++)
        {
            File.WriteAllText(Path.Combine(DocumentsDir, $"doc-00{i}.txt"), $"placeholder content {i}");
        }

        Env = new Dictionary<string, string>
        {
            ["COMPOSE_PROJECT_NAME"] = _project,
            ["POSTGRES_DB"] = "probe_db",
            ["POSTGRES_USER"] = "probe",
            ["POSTGRES_PASSWORD"] = Password,
        };

        var up = BackupTestSupport.Run("docker", ["compose", "-f", BackupTestSupport.ComposeFile, "up", "-d", "--wait", "postgres", "qdrant"], Env);
        Assert.True(up.ExitCode == 0, "compose up failed: " + up.Combined.Replace(Password, "***", StringComparison.Ordinal));

        var pgSeed = BackupTestSupport.RunInline("""
            $pg = @('compose', '-f', (Get-ComposeFile), 'exec', '-T', 'postgres')
            $sql = "CREATE TABLE seed_items (id int PRIMARY KEY); INSERT INTO seed_items VALUES (1), (2);"
            Invoke-Native 'docker' ($pg + @('sh', '-c', 'psql -v ON_ERROR_STOP=1 -U $POSTGRES_USER -d $POSTGRES_DB -f -')) -InputText $sql -Throw | Out-Null
            """, Env);
        Assert.True(pgSeed.ExitCode == 0, "postgres seed failed: " + pgSeed.Combined);

        // The schema comes from the generated migration SQL, piped in through the throwaway container; no port is published.
        var migrationSql = Path.Combine(_root, "migrations.sql");
        File.WriteAllText(migrationSql, MigrationSql.GenerateFullScript());
        var schemaEnv = new Dictionary<string, string>(Env) { ["PAH_MIGRATION_SQL"] = migrationSql };
        var schema = BackupTestSupport.RunInline("""
            $pg = @('compose', '-f', (Get-ComposeFile), 'exec', '-T', 'postgres')
            $sql = Get-Content -Raw -LiteralPath $env:PAH_MIGRATION_SQL
            Invoke-Native 'docker' ($pg + @('sh', '-c', 'psql -v ON_ERROR_STOP=1 -U $POSTGRES_USER -d $POSTGRES_DB -f -')) -InputText $sql -Throw | Out-Null
            $row = "INSERT INTO test_records (id, text, created_at) VALUES (gen_random_uuid(), 'placeholder record', now());"
            Invoke-Native 'docker' ($pg + @('sh', '-c', 'psql -v ON_ERROR_STOP=1 -U $POSTGRES_USER -d $POSTGRES_DB -f -')) -InputText $row -Throw | Out-Null
            """, schemaEnv);
        Assert.True(schema.ExitCode == 0, "migration schema failed: " + schema.Combined);

        var seed = BackupTestSupport.RunInline($$$"""
            $qd = @('compose', '-f', (Get-ComposeFile), 'exec', '-T', 'qdrant')
            Invoke-QdrantHttp $qd 'PUT' '/collections/probe_collection' '{"vectors":{"size":4,"distance":"Cosine"}}' | Out-Null
            $points = (1..{{{QdrantPoints}}} | ForEach-Object { '{"id":' + $_ + ',"vector":[0.1,0.2,0.3,0.' + $_ + ']}' }) -join ','
            Invoke-QdrantHttp $qd 'PUT' '/collections/probe_collection/points?wait=true' ('{"points":[' + $points + ']}') | Out-Null
            """, Env);
        Assert.True(seed.ExitCode == 0, "qdrant seed failed: " + seed.Combined);

        GitStatusBefore = GitStatus();
        PlainBackup = BackupTestSupport.RunScript("backup.ps1", ["-BackupRoot", BackupRoot, "-DocumentsDir", DocumentsDir], Env);
        QdrantBackup = BackupTestSupport.RunScript("backup.ps1", ["-BackupRoot", BackupRoot, "-DocumentsDir", DocumentsDir, "-IncludeQdrant"], Env);
        GitStatusAfter = GitStatus();
        PlainSet = LastLine(PlainBackup.Stdout);
        QdrantSet = LastLine(QdrantBackup.Stdout);

        IsolationBefore = Isolation();
        GoodCheck = RestoreCheck(PlainSet);
        IsolationAfter = Isolation();
        Leftovers = FindLeftovers();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (_root.Length > 0)
        {
            BackupTestSupport.Run("docker", ["compose", "-f", BackupTestSupport.ComposeFile, "down", "-v", "--remove-orphans"], Env);
            BackupTestSupport.TryDelete(_root);
        }

        return ValueTask.CompletedTask;
    }

    public ProcessResult RestoreCheck(string set, params string[] extraArgs) =>
        BackupTestSupport.RunScript("restore-check.ps1", ["-BackupSet", set, .. extraArgs], Env);

    /// <summary>Copies a backup set so a test can damage it.</summary>
    public string CopySet(string set)
    {
        var copy = Path.Combine(_root, $"copy-{Guid.NewGuid():N}");
        CopyDirectory(set, copy);
        return copy;
    }

    public static void EditJson(string file, Action<JsonNode> edit)
    {
        var node = JsonNode.Parse(File.ReadAllText(file))!;
        edit(node);
        File.WriteAllText(file, node.ToJsonString());
    }

    public string FindLeftovers()
    {
        var containers = BackupTestSupport.Run("docker", ["ps", "-a", "--filter", "name=pah-restorecheck", "--format", "{{.Names}}"]).Stdout.Trim();
        var networks = BackupTestSupport.Run("docker", ["network", "ls", "--filter", "name=pah-restorecheck", "--format", "{{.Name}}"]).Stdout.Trim();
        var dirs = string.Join(",", Directory.GetDirectories(Path.GetTempPath(), "pah-restorecheck-*"));
        return $"{containers}|{networks}|{dirs}";
    }

    private IsolationSnapshot Isolation()
    {
        var containers = BackupTestSupport.Run("docker", ["ps", "-q", "--no-trunc", "--filter", $"label=com.docker.compose.project={_project}"], Env).Stdout.Trim();
        var volume = BackupTestSupport.Run("docker", ["volume", "inspect", $"{_project}_postgres_data", "--format", "{{.Name}} {{.CreatedAt}} {{.Mountpoint}}"], Env).Stdout.Trim();
        return new IsolationSnapshot(containers, volume);
    }

    private static string GitStatus() =>
        BackupTestSupport.Run("git", ["status", "--porcelain"]).Stdout;

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).LastOrDefault() ?? "";

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.GetDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
    }
}

[CollectionDefinition("backup-docker")]
public sealed class BackupDockerCollection : ICollectionFixture<BackupStackFixture>
{
}
