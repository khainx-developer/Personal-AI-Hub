using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Migrator;

internal static class MigrationExitCodes
{
    public const int Success = 0;
    public const int MissingConnectionString = 2;
    public const int Failed = 1;
}

internal sealed class MigrationRunner(ILogger<MigrationRunner> logger)
{
    // Never logs the connection string: it can hold credentials.
    public async Task<int> RunAsync(string? connectionString, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            logger.LogError("No connection string given; nothing was applied");
            return MigrationExitCodes.MissingConnectionString;
        }

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            await using var context = new AppDbContext(options);
            await context.Database.MigrateAsync(cancellationToken);
            logger.LogInformation("Database migrations applied");
            return MigrationExitCodes.Success;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Only the exception type is logged; provider messages can echo connection details.
            logger.LogError("Applying migrations failed: {ExceptionType}", ex.GetType().Name);
            return MigrationExitCodes.Failed;
        }
    }
}
