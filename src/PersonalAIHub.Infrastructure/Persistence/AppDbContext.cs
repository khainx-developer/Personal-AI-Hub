using Microsoft.EntityFrameworkCore;

namespace PersonalAIHub.Infrastructure.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // Environment variable form is ConnectionStrings__Postgres.
    public const string ConnectionStringName = "ConnectionStrings:Postgres";

    // No entities yet. Call ApplyConfigurationsFromAssembly once a module adds an IEntityTypeConfiguration<T>.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
    }
}
