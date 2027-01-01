using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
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
    // ASCII "PAH" in the high bytes; any fixed value works as long as every run uses the same one.
    private const long MigrationLockKey = 0x5041480001;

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
            // A session-level lock makes a second concurrent run wait instead of racing on __EFMigrationsHistory.
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using (var lockCommand = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", connection))
            {
                lockCommand.Parameters.AddWithValue("key", MigrationLockKey);
                await lockCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connection)
                .Options;
            await using var context = new AppDbContext(options);
            await context.Database.MigrateAsync(cancellationToken);
            await LocalChatRouteSeeder.SeedAsync(context, cancellationToken);
            logger.LogInformation("Database migrations applied and local chat route seeded");
            return MigrationExitCodes.Success;
        }
        catch (OperationCanceledException)
        {
            logger.LogError("Applying migrations was cancelled; nothing further was applied");
            return MigrationExitCodes.Failed;
        }
        catch (Exception ex)
        {
            // Only the exception type is logged; provider messages can echo connection details.
            logger.LogError("Applying migrations failed: {ExceptionType}", ex.GetType().Name);
            return MigrationExitCodes.Failed;
        }
    }
}
