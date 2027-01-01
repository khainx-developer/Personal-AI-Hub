namespace PersonalAIHub.Infrastructure.Tests.Backup;

public sealed class MigrationSqlTests
{
    [Fact]
    public void Full_script_creates_every_table_without_opening_a_connection()
    {
        var sql = MigrationSql.GenerateFullScript();

        Assert.Contains("CREATE TABLE test_records", sql, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE routing_rules", sql, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE model_capabilities", sql, StringComparison.Ordinal);
        Assert.Contains("__EFMigrationsHistory", sql, StringComparison.Ordinal);
    }
}
