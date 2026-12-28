using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Infrastructure.Health;

internal sealed class QdrantHealthCheck(
    HttpClient httpClient, string baseUrl, IOptions<HealthOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Value.ProbeTimeout);
        try
        {
            var uri = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), "readyz");
            using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy("Qdrant is reachable.")
                : HealthCheckResult.Unhealthy("Qdrant is not ready.");
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Qdrant is not reachable.");
        }
    }
}
