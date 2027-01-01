using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Tests.Backup;

internal static class MigrationSql
{
    // Unreachable placeholder: generating a script compares migrations and opens no connection.
    private const string Placeholder =
        "Host=localhost;Port=1;Database=placeholder;Username=placeholder;Password=placeholder";

    public static string GenerateFullScript()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Placeholder).Options;
        using var context = new AppDbContext(options);
        return ((IInfrastructure<IServiceProvider>)context.Database).GetService<IMigrator>().GenerateScript();
    }
}
