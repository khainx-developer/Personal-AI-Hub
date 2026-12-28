using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace PersonalAIHub.Application.Gateway;

public static class GatewayServiceCollectionExtensions
{
    public static IServiceCollection AddGatewayRouting(this IServiceCollection services)
    {
        services.AddOptions<ComplexityScorerOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ComplexityScorerOptions>, ComplexityScorerOptionsValidator>());
        services.TryAddSingleton<IComplexityScorer, HeuristicComplexityScorer>();
        services.TryAddSingleton<ITaskClassifier, TaskClassifier>();
        services.TryAddScoped<ModelRouter>();
        return services;
    }
}
