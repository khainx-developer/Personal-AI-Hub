using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PersonalAIHub.Worker;

internal sealed class WorkerLivenessHealthCheck(TimeProvider timeProvider) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var data = new Dictionary<string, object>
        {
            ["checkedAtUtc"] = timeProvider.GetUtcNow(),
        };
        return Task.FromResult(HealthCheckResult.Healthy(data: data));
    }
}
