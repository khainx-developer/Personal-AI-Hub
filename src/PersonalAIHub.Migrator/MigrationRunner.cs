using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Migrator;

internal static partial class MigrationRunner
{
    public const string ConnectionStringVariable = "ConnectionStrings__Postgres";

    public const int Success = 0;
    public const int Failure = 1;

    public static async Task<int> RunAsync(string? connectionString, ILogger logger, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            LogMissingConnectionString(logger, ConnectionStringVariable);
            return Failure;
        }

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await using var db = new AppDbContext(options);
            await db.Database.MigrateAsync(cancellationToken);
            LogMigrated(logger);
            return Success;
        }
        catch (Exception ex)
        {
            // Type and message only: never the connection string or the exception object, which may carry it.
            LogFailed(logger, ex.GetType().Name, ex.Message);
            return Failure;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Migration not run: environment variable {Variable} is not set.")]
    private static partial void LogMissingConnectionString(ILogger logger, string variable);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pending AppDbContext migrations applied.")]
    private static partial void LogMigrated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Migration failed: {ErrorType}: {ErrorMessage}")]
    private static partial void LogFailed(ILogger logger, string errorType, string errorMessage);
}
