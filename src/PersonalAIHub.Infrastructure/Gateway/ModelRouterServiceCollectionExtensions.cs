using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Application.Gateway;
using PersonalAIHub.Infrastructure.Health;
using PersonalAIHub.Infrastructure.Persistence;

namespace PersonalAIHub.Infrastructure.Gateway;

public static class ModelRouterServiceCollectionExtensions
{
    public static IServiceCollection AddModelRouter(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddGatewayRouting();
        services.AddOptions<ComplexityScorerOptions>()
            .Bind(configuration.GetSection(ComplexityScorerOptions.SectionName));

        // The connection string is read when the context is first built, so registration opens no connection.
        services.AddDbContext<AppDbContext>(o => o
            .UseNpgsql(configuration[DependencyHealthChecksExtensions.PostgresSetting]));
        services.AddScoped<IRoutingRuleStore, RoutingRuleStore>();
        return services;
    }
}
