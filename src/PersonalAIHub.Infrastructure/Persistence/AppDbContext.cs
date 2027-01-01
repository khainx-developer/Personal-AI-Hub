using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Domain.Routing;
using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Infrastructure.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<RoutingRule> RoutingRules => Set<RoutingRule>();

    public DbSet<ModelCapability> ModelCapabilities => Set<ModelCapability>();

    public DbSet<TestRecord> TestRecords => Set<TestRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
