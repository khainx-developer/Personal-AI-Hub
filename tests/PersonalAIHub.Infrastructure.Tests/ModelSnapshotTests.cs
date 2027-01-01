using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Tests;

public sealed class ModelSnapshotTests
{
    // Unreachable placeholder: HasPendingModelChanges compares models and opens no connection.
    private const string Placeholder =
        "Host=localhost;Port=1;Database=placeholder;Username=placeholder;Password=placeholder";

    [Fact]
    public async Task Model_has_no_changes_missing_from_the_migrations()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Placeholder).Options;
        await using var context = new AppDbContext(options);

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Migrations_are_Initial_then_AddModelRouter_then_AddTestRecords()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Placeholder).Options;
        using var context = new AppDbContext(options);

        var migrations = context.Database.GetMigrations().ToList();

        Assert.Equal(3, migrations.Count);
        Assert.EndsWith("_Initial", migrations[0], StringComparison.Ordinal);
        Assert.EndsWith("_AddModelRouter", migrations[1], StringComparison.Ordinal);
        Assert.EndsWith("_AddTestRecords", migrations[2], StringComparison.Ordinal);
    }
}
