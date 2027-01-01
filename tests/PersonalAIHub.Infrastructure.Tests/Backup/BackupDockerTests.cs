using System.Text.Json.Nodes;

namespace PersonalAIHub.Infrastructure.Tests.Backup;

[Collection("backup-docker")]
public sealed class BackupDockerTests(BackupStackFixture stack)
{
    private BackupStackFixture Stack
    {
        get
        {
            Assert.SkipWhen(stack.SkipReason.Length > 0, stack.SkipReason);
            return stack;
        }
    }

    [Fact]
    public void Backup_succeeds_and_writes_only_outside_the_repo()
    {
        var s = Stack;

        Assert.Equal(0, s.PlainBackup.ExitCode);
        Assert.Equal(0, s.QdrantBackup.ExitCode);
        Assert.Equal(s.GitStatusBefore, s.GitStatusAfter);
        Assert.StartsWith(s.BackupRoot, s.PlainSet, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(s.PlainSet, "postgres.dump")));
        Assert.True(File.Exists(Path.Combine(s.PlainSet, "documents.tar.gz")));
        Assert.True(File.Exists(Path.Combine(s.PlainSet, "manifest.json")));
        Assert.False(Directory.Exists(Path.Combine(s.PlainSet, "qdrant")));
        Assert.True(File.Exists(Path.Combine(s.QdrantSet, "qdrant", "probe_collection.snapshot")));
    }

    [Fact]
    public void Manifest_lists_the_pinned_images_models()
    {
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(Stack.PlainSet, "manifest.json")))!;
        var models = File.ReadAllLines(Path.Combine(BackupTestSupport.BackupDir, "models.txt"))
            .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToArray();

        Assert.Equal("ollama/ollama:0.40.26", (string?)manifest["images"]!["ollama"]);
        Assert.Equal("pgvector/pgvector:pg17", (string?)manifest["images"]!["postgres"]);
        Assert.Equal(models, manifest["ollamaModels"]!.AsArray().Select(n => (string?)n).ToArray());
        Assert.Null(manifest["testRecord"]);
        Assert.Null(manifest["qdrant"]);
    }

    [Fact]
    public void Backup_and_restore_output_hold_no_secret()
    {
        var s = Stack;
        var all = string.Join('\n', s.PlainBackup.Combined, s.QdrantBackup.Combined, s.GoodCheck.Combined);
        foreach (var name in new[] { "manifest.json", "rowcounts.json", "files.json" })
        {
            all += File.ReadAllText(Path.Combine(s.PlainSet, name));
        }

        Assert.DoesNotContain(BackupStackFixture.Password, all);
        Assert.DoesNotContain("POSTGRES_PASSWORD", all);
        Assert.DoesNotContain("\"Env\"", all);
    }

    [Fact]
    public void Backup_counts_the_migrated_test_records_table()
    {
        var counts = JsonNode.Parse(File.ReadAllText(Path.Combine(Stack.PlainSet, "rowcounts.json")))!;

        Assert.Equal(1, (int?)counts["public.test_records"]);
    }

    [Fact]
    public void Restore_check_passes_on_a_good_set_and_reports_qdrant_as_skipped()
    {
        var r = Stack.GoodCheck;

        Assert.Equal(0, r.ExitCode);
        Assert.Contains("PASS     postgres-rowcounts", r.Stdout);
        Assert.DoesNotContain("postgres-testrecord", r.Stdout);
        Assert.Contains("PASS     files-count-checksums", r.Stdout);
        Assert.Contains("SKIPPED  qdrant-pointcount", r.Stdout);
        Assert.DoesNotContain("FAIL", r.Stdout);
    }

    [Fact]
    public void Restore_check_never_touches_the_live_stack_and_cleans_up()
    {
        var s = Stack;

        Assert.NotEmpty(s.IsolationBefore.LiveContainers);
        Assert.NotEmpty(s.IsolationBefore.VolumeIdentity);
        Assert.Equal(s.IsolationBefore, s.IsolationAfter);
        Assert.Equal("||", s.Leftovers);
    }

    [Fact]
    public void Restore_check_cleans_up_after_a_forced_failure()
    {
        var s = Stack;
        var copy = s.CopySet(s.PlainSet);
        File.WriteAllText(Path.Combine(copy, "postgres.dump"), "not a dump");

        var r = s.RestoreCheck(copy);

        Assert.NotEqual(0, r.ExitCode);
        Assert.Contains("FAIL     postgres-rowcounts", r.Stdout);
        Assert.Equal("||", s.FindLeftovers());
    }

    [Fact]
    public void Row_count_mismatch_fails_naming_the_condition()
    {
        var s = Stack;
        var copy = s.CopySet(s.PlainSet);
        BackupStackFixture.EditJson(Path.Combine(copy, "rowcounts.json"), n =>
        {
            var obj = n.AsObject();
            var key = obj.First().Key;
            obj[key] = (long)obj[key]! + 1;
        });

        var r = s.RestoreCheck(copy);

        Assert.NotEqual(0, r.ExitCode);
        Assert.Contains("FAIL     postgres-rowcounts", r.Stdout);
    }

    [Fact]
    public void Changed_document_archive_fails_naming_the_condition()
    {
        var s = Stack;
        var copy = s.CopySet(s.PlainSet);
        BackupStackFixture.EditJson(Path.Combine(copy, "files.json"), n =>
        {
            var hashes = n["sha256"]!.AsObject();
            hashes[hashes.First().Key] = new string('0', 64);
        });

        var r = s.RestoreCheck(copy);

        Assert.NotEqual(0, r.ExitCode);
        Assert.Contains("FAIL     files-count-checksums", r.Stdout);
        Assert.Contains("checksum differs", r.Stdout);
    }

    [Fact]
    public void Qdrant_point_count_passes_when_the_snapshot_restores_to_the_same_count()
    {
        var s = Stack;
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(s.QdrantSet, "manifest.json")))!;
        Assert.Equal(BackupStackFixture.QdrantPoints, (int)manifest["qdrant"]!["probe_collection"]!);

        var r = s.RestoreCheck(s.QdrantSet);

        Assert.Equal(0, r.ExitCode);
        Assert.Contains("PASS     qdrant-pointcount", r.Stdout);
    }

    [Fact]
    public void Qdrant_point_count_mismatch_fails_naming_the_condition()
    {
        var s = Stack;
        var copy = s.CopySet(s.QdrantSet);
        BackupStackFixture.EditJson(Path.Combine(copy, "manifest.json"), n => n["qdrant"]!["probe_collection"] = BackupStackFixture.QdrantPoints + 1);

        var r = s.RestoreCheck(copy);

        Assert.NotEqual(0, r.ExitCode);
        Assert.Contains("FAIL     qdrant-pointcount", r.Stdout);
        Assert.Contains("PASS     postgres-rowcounts", r.Stdout);
    }

    [Fact]
    public void Skip_qdrant_reports_skipped_not_failed_even_when_the_set_has_a_snapshot()
    {
        var r = Stack.RestoreCheck(Stack.QdrantSet, "-SkipQdrant");

        Assert.Equal(0, r.ExitCode);
        Assert.Contains("SKIPPED  qdrant-pointcount", r.Stdout);
    }
}
