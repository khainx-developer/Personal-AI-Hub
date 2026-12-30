using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Application.Routing;

namespace PersonalAIHub.Infrastructure.Routing;

public static class RoutingServiceCollectionExtensions
{
    public static IServiceCollection AddModelRouting(this IServiceCollection services)
    {
        services.AddSingleton<IRoutingPolicy, RoutingPolicy>();
        services.AddScoped<IRoutingRuleStore, EfRoutingRuleStore>();
        services.AddScoped<ModelRouter>();
        return services;
    }
}
