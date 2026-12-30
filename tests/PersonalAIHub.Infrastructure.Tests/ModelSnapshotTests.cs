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
    public void Initial_migration_is_the_only_migration()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Placeholder).Options;
        using var context = new AppDbContext(options);

        var migration = Assert.Single(context.Database.GetMigrations());
        Assert.EndsWith("_Initial", migration, StringComparison.Ordinal);
    }
}
