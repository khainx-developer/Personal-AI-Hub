using System.Globalization;

namespace PersonalAIHub.Infrastructure.Tests.Backup;

public sealed class BackupLibTests
{
    private const string PlaceholderPassword = "placeholder-pw-0000";

    private static void RequirePowerShell() =>
        Assert.SkipUnless(BackupTestSupport.PowerShellAvailable, "Windows PowerShell is not available.");

    [Fact]
    public void Retention_after_40_daily_runs_keeps_7_daily_and_4_weekly()
    {
        RequirePowerShell();
        var root = BackupTestSupport.NewTempDir();
        try
        {
            var now = new DateTime(2026, 12, 29, 3, 0, 0);
            var all = Enumerable.Range(0, 40).Select(i => BackupTestSupport.SetName(now.AddDays(-i))).ToList();
            foreach (var name in all)
            {
                Directory.CreateDirectory(Path.Combine(root, name));
                File.WriteAllText(Path.Combine(root, name, "manifest.json"), "{}");
            }

            var result = BackupTestSupport.RunInline($"Invoke-Retention '{root}' ([datetime]'2026-12-29T04:00:00') | Out-Null");

            Assert.Equal(0, result.ExitCode);
            var kept = Directory.GetDirectories(root).Select(Path.GetFileName).OfType<string>().OrderDescending().ToList();
            Assert.Equal(11, kept.Count);
            Assert.Equal(all.Take(7), kept.Take(7));

            var weekly = kept.Skip(7).ToList();
            var older = all.Skip(7).ToList();
            var expected = older
                .GroupBy(IsoWeek)
                .Take(4)
                .Select(g => g.Max()!)
                .OrderDescending()
                .ToList();
            Assert.Equal(expected, weekly);
            Assert.Equal(4, weekly.Select(IsoWeek).Distinct().Count());
        }
        finally
        {
            BackupTestSupport.TryDelete(root);
        }
    }

    [Fact]
    public void Retention_with_few_sets_keeps_all_and_tolerates_an_empty_folder()
    {
        RequirePowerShell();
        var root = BackupTestSupport.NewTempDir();
        var emptyRoot = BackupTestSupport.NewTempDir();
        try
        {
            string[] names = ["20261227-030000", "20261228-030000", "20261229-030000"];
            foreach (var name in names)
            {
                Directory.CreateDirectory(Path.Combine(root, name));
            }

            Directory.CreateDirectory(Path.Combine(root, "not-a-backup-set"));

            var kept = BackupTestSupport.RunInline($"Invoke-Retention '{root}' ([datetime]'2026-12-30') | Out-Null");
            var empty = BackupTestSupport.RunInline($"Invoke-Retention '{emptyRoot}' ([datetime]'2026-12-30') | Out-Null");

            Assert.Equal(0, kept.ExitCode);
            Assert.Equal(0, empty.ExitCode);
            Assert.Equal(4, Directory.GetDirectories(root).Length);
        }
        finally
        {
            BackupTestSupport.TryDelete(root);
            BackupTestSupport.TryDelete(emptyRoot);
        }
    }

    [Fact]
    public void Retention_weekly_pick_follows_iso_weeks_across_a_year_boundary()
    {
        RequirePowerShell();
        // 2025-12-29 .. 2026-01-04 is ISO week 2026-W01, although it spans two calendar years.
        var result = BackupTestSupport.RunInline(
            "(Select-BackupSetsToKeep @('20260104-120000','20260101-120000','20251229-120000','20251228-120000','20251222-120000') 1 2) -join ','");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("20260104-120000,20260101-120000,20251228-120000", result.Stdout.Trim());
    }

    [Fact]
    public void Retention_ignores_sets_dated_after_now()
    {
        RequirePowerShell();
        var root = BackupTestSupport.NewTempDir();
        try
        {
            string[] names = ["20261201-030000", "20261202-030000", "20271231-030000"];
            foreach (var name in names)
            {
                Directory.CreateDirectory(Path.Combine(root, name));
            }

            var result = BackupTestSupport.RunInline($"Invoke-Retention '{root}' ([datetime]'2026-12-30') | Out-Null");

            Assert.Equal(0, result.ExitCode);
            Assert.Equal(3, Directory.GetDirectories(root).Length);
        }
        finally
        {
            BackupTestSupport.TryDelete(root);
        }
    }

    [Fact]
    public void Repo_path_guard_rejects_paths_inside_the_repo_and_accepts_others()
    {
        RequirePowerShell();
        var repo = BackupTestSupport.RepoRoot;
        var script = $$"""
            $repo = '{{repo}}'
            function Probe([string]$p) { try { Assert-OutsideRepo $p $repo; 'OK' } catch { 'THROW' } }
            "inside=" + (Probe (Join-Path $repo 'artifacts\backups'))
            "repo=" + (Probe $repo)
            "traversal=" + (Probe (Join-Path $repo 'artifacts\..\deploy\x'))
            "case=" + (Probe ((Join-Path $repo 'ARTIFACTS\Backups').ToUpperInvariant()))
            "escape=" + (Probe (Join-Path $repo '..\elsewhere'))
            "sibling=" + (Probe ($repo + '-sibling\backups'))
            "outside=" + (Probe (Join-Path $env:TEMP 'pah-guard'))
            """;

        var result = BackupTestSupport.RunInline(script);

        Assert.Equal(0, result.ExitCode);
        var lines = result.Stdout.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();
        Assert.Contains("inside=THROW", lines);
        Assert.Contains("repo=THROW", lines);
        Assert.Contains("traversal=THROW", lines);
        Assert.Contains("case=THROW", lines);
        Assert.Contains("escape=OK", lines);
        Assert.Contains("sibling=OK", lines);
        Assert.Contains("outside=OK", lines);
    }

    [Fact]
    public void Backup_with_a_root_inside_the_repo_fails_without_writing_anything()
    {
        RequirePowerShell();
        var docs = BackupTestSupport.NewTempDir();
        var inside = Path.Combine(BackupTestSupport.RepoRoot, "artifacts", $"bktest-guard-{Guid.NewGuid():N}");
        try
        {
            var result = BackupTestSupport.RunScript("backup.ps1", ["-BackupRoot", inside, "-DocumentsDir", docs]);

            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains("inside the repository", result.Combined);
            Assert.False(Directory.Exists(inside));
        }
        finally
        {
            BackupTestSupport.TryDelete(docs);
        }
    }

    [Fact]
    public void Backup_with_a_missing_documents_dir_fails_and_leaves_no_set_folder()
    {
        RequirePowerShell();
        var root = BackupTestSupport.NewTempDir();
        try
        {
            var missing = Path.Combine(root, "no-such-documents");

            var result = BackupTestSupport.RunScript("backup.ps1", ["-BackupRoot", Path.Combine(root, "sets"), "-DocumentsDir", missing]);

            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains("does not exist", result.Combined);
            Assert.False(Directory.Exists(Path.Combine(root, "sets")));
        }
        finally
        {
            BackupTestSupport.TryDelete(root);
        }
    }

    [Fact]
    public void File_manifest_check_passes_for_an_untouched_archive()
    {
        RequirePowerShell();
        var lines = ArchiveRoundTrip(tamper: "");

        Assert.Equal(["COUNT=3", "DIFFS=0"], lines);
    }

    [Fact]
    public void File_manifest_check_names_a_changed_file()
    {
        RequirePowerShell();
        var lines = ArchiveRoundTrip(tamper: "Set-Content -LiteralPath (Join-Path $extract 'doc-002.txt') -Value 'changed placeholder'");

        Assert.Contains(lines, l => l.StartsWith("DIFF=checksum differs: doc-002.txt", StringComparison.Ordinal));
    }

    [Fact]
    public void File_manifest_check_reports_a_removed_file_and_the_count()
    {
        RequirePowerShell();
        var lines = ArchiveRoundTrip(tamper: "Remove-Item -LiteralPath (Join-Path $extract 'doc-003.txt')");

        Assert.Contains("DIFF=missing file: doc-003.txt", lines);
        Assert.Contains(lines, l => l.StartsWith("DIFF=file count", StringComparison.Ordinal));
    }

    private static List<string> ArchiveRoundTrip(string tamper)
    {
        var root = BackupTestSupport.NewTempDir();
        try
        {
            var script = $$"""
                $root = '{{root}}'
                $src = Join-Path $root 'src'
                New-Item -ItemType Directory -Path $src | Out-Null
                1..3 | ForEach-Object { Set-Content -LiteralPath (Join-Path $src ('doc-00{0}.txt' -f $_)) -Value "placeholder content $_" }
                $expected = Get-FileManifest $src | ConvertTo-Json -Depth 5 | ConvertFrom-Json
                New-DocumentsArchive $src (Join-Path $root 'documents.tar.gz')
                $extract = Join-Path $root 'extract'
                Expand-DocumentsArchive (Join-Path $root 'documents.tar.gz') $extract
                {{tamper}}
                $actual = Get-FileManifest $extract | ConvertTo-Json -Depth 5 | ConvertFrom-Json
                $diffs = @(Compare-FileManifest $expected $actual)
                "COUNT=$($expected.count)"
                if ($diffs.Count -eq 0) { 'DIFFS=0' } else { $diffs | ForEach-Object { "DIFF=$_" } }
                """;
            var result = BackupTestSupport.RunInline(script);
            Assert.Equal(0, result.ExitCode);
            return result.Stdout.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();
        }
        finally
        {
            BackupTestSupport.TryDelete(root);
        }
    }

    [Fact]
    public void Safe_log_redacts_the_database_password()
    {
        RequirePowerShell();
        var env = new Dictionary<string, string> { ["POSTGRES_PASSWORD"] = PlaceholderPassword };

        var result = BackupTestSupport.RunInline($"Write-SafeLog 'connecting with {PlaceholderPassword} now'", env);

        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain(PlaceholderPassword, result.Combined);
        Assert.Contains("connecting with *** now", result.Stdout);
    }

    [Fact]
    public void Native_failures_do_not_leak_the_database_password()
    {
        RequirePowerShell();
        var env = new Dictionary<string, string> { ["POSTGRES_PASSWORD"] = PlaceholderPassword };

        var script = $$"""
            $f = Join-Path $env:TEMP ('pah-fail-' + [guid]::NewGuid().ToString('N') + '.ps1')
            Set-Content -LiteralPath $f -Value ('[Console]::Error.WriteLine("bad ' + $env:POSTGRES_PASSWORD + '"); exit 3')
            try { Invoke-Native 'powershell.exe' @('-NoProfile', '-File', $f) -Throw } catch { Write-SafeLog $_.Exception.Message }
            Remove-Item -LiteralPath $f
            """;
        var result = BackupTestSupport.RunInline(script, env);

        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain(PlaceholderPassword, result.Combined);
        Assert.Contains("exit 3", result.Stdout);
    }

    [Fact]
    public void Pinned_images_come_from_the_compose_file_and_models_file_is_parsed()
    {
        RequirePowerShell();
        var models = Path.Combine(BackupTestSupport.NewTempDir(), "models.txt");
        File.WriteAllText(models, "# comment\r\nmodel-a:1b\r\n\r\n  model-b:2b  \r\n");
        try
        {
            var result = BackupTestSupport.RunInline(
                $"$i = Get-ComposeImages; \"postgres=$($i.postgres)\"; \"qdrant=$($i.qdrant)\"; \"ollama=$($i.ollama)\"; \"models=\" + ((Get-PinnedModels '{models}') -join ','); \"shipped=\" + (@(Get-PinnedModels).Count)");

            Assert.Equal(0, result.ExitCode);
            var compose = File.ReadAllText(BackupTestSupport.ComposeFile);
            foreach (var image in new[] { "pgvector/pgvector:pg17", "qdrant/qdrant:v1.21.0", "ollama/ollama:0.40.26" })
            {
                Assert.Contains($"image: {image}", compose);
                Assert.Contains(image, result.Stdout);
            }

            Assert.Contains("models=model-a:1b,model-b:2b", result.Stdout);
            Assert.Contains("shipped=0", result.Stdout);
        }
        finally
        {
            BackupTestSupport.TryDelete(Path.GetDirectoryName(models)!);
        }
    }

    [Fact]
    public void Scratch_containers_publish_no_ports_and_mount_no_named_volume()
    {
        var script = File.ReadAllText(Path.Combine(BackupTestSupport.BackupDir, "restore-check.ps1"));

        Assert.DoesNotContain("'-p'", script);
        Assert.DoesNotContain("--publish", script);
        Assert.DoesNotContain("--volume", script);
        Assert.DoesNotContain("'compose'", script);
        Assert.DoesNotContain("postgres_data", script);
    }

    private static string IsoWeek(string setName)
    {
        var date = DateTime.ParseExact(setName, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return $"{ISOWeek.GetYear(date)}-W{ISOWeek.GetWeekOfYear(date):00}";
    }
}
