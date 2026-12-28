using Microsoft.EntityFrameworkCore;
using PersonalAIHub.Infrastructure.Gateway;

namespace PersonalAIHub.Infrastructure.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<RoutingRuleEntity> RoutingRules => Set<RoutingRuleEntity>();

    public DbSet<ModelCapabilityEntity> ModelCapabilities => Set<ModelCapabilityEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
