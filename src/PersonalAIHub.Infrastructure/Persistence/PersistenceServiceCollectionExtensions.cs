using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Infrastructure.Health;

namespace PersonalAIHub.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    // AppDbContext is internal, so hosts get it only through this method. No connection is opened here.
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration[DependencyHealthChecksExtensions.PostgresSetting]));
        return services;
    }
}
