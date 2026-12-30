using Microsoft.EntityFrameworkCore;

namespace PersonalAIHub.Infrastructure.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // No entities yet. Call ApplyConfigurationsFromAssembly once a module adds an IEntityTypeConfiguration<T>.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
    }
}
