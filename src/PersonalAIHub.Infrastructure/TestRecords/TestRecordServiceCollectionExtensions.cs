using Microsoft.Extensions.DependencyInjection;
using PersonalAIHub.Application.TestRecords;

namespace PersonalAIHub.Infrastructure.TestRecords;

public static class TestRecordServiceCollectionExtensions
{
    public static IServiceCollection AddTestRecords(this IServiceCollection services)
    {
        services.AddScoped<ITestRecordStore, EfTestRecordStore>();
        services.AddScoped<TestRecordService>();
        return services;
    }
}
