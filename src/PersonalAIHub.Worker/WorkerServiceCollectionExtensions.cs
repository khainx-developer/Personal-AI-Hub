using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PersonalAIHub.Infrastructure.Gateway;
using PersonalAIHub.Infrastructure.Health;
using PersonalAIHub.Infrastructure.Logging;

namespace PersonalAIHub.Worker;

public static class WorkerServiceCollectionExtensions
{
    public static IServiceCollection AddWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddDependencyHealthChecks(configuration);
        services.AddJsonConsoleLogging(configuration);
        services.AddModelRouter(configuration);
        services.AddHealthChecks().AddCheck<WorkerLivenessHealthCheck>(
            "liveness", tags: [DependencyHealthChecksExtensions.LiveTag]);
        services.AddHostedService<StartupHealthReporter>();
        return services;
    }
}
