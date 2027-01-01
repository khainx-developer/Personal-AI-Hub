namespace PersonalAIHub.Infrastructure.Tests.Migrations;

internal static class MigrationSourceText
{
    public static string ExtractUp(string source)
    {
        var start = source.IndexOf("void Up(", StringComparison.Ordinal);
        var end = source.IndexOf("void Down(", StringComparison.Ordinal);
        return source[start..end];
    }

    public static bool DropsData(string up) =>
        up.Contains("DropColumn", StringComparison.Ordinal) || up.Contains("DropTable", StringComparison.Ordinal);
}

public sealed class NoDropInMigrationTests
{
    [Fact]
    public void AddTestRecords_up_has_no_drop()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PersonalAIHub.Infrastructure")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var file = Directory.GetFiles(
            Path.Combine(dir.FullName, "src", "PersonalAIHub.Infrastructure", "Persistence", "Migrations"),
            "*_AddTestRecords.cs").Single();
        var up = MigrationSourceText.ExtractUp(File.ReadAllText(file));

        Assert.False(MigrationSourceText.DropsData(up));
        Assert.DoesNotContain("AddColumn", up, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_fails_on_a_drop_in_Up_but_ignores_Down()
    {
        const string dropInUp = "void Up(b) { b.DropTable(\"t\"); } void Down(b) { }";
        const string dropInDown = "void Up(b) { b.CreateTable(\"t\"); } void Down(b) { b.DropTable(\"t\"); }";

        Assert.True(MigrationSourceText.DropsData(MigrationSourceText.ExtractUp(dropInUp)));
        Assert.False(MigrationSourceText.DropsData(MigrationSourceText.ExtractUp(dropInDown)));
    }
}
