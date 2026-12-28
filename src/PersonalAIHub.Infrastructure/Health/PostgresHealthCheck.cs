using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Npgsql;

namespace PersonalAIHub.Infrastructure.Health;

internal sealed class PostgresHealthCheck(
    string connectionString, IOptions<HealthOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Value.ProbeTimeout);
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(timeout.Token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(timeout.Token);
            return HealthCheckResult.Healthy("PostgreSQL is reachable.");
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Exception text can carry the connection string, so only a fixed description is returned.
            return HealthCheckResult.Unhealthy("PostgreSQL is not reachable.");
        }
    }
}
