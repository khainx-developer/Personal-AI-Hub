using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PersonalAIHub.Infrastructure.Gateway;

internal sealed class RoutingRuleConfiguration : IEntityTypeConfiguration<RoutingRuleEntity>
{
    public void Configure(EntityTypeBuilder<RoutingRuleEntity> b)
    {
        b.ToTable("routing_rules");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(e => e.TaskType).HasColumnName("task_type").HasMaxLength(50).IsRequired();
        b.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(50).IsRequired();
        b.Property(e => e.ModelName).HasColumnName("model_name").HasMaxLength(200).IsRequired();
        b.Property(e => e.Enabled).HasColumnName("enabled").IsRequired();
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at").IsRequired();
        // One rule per task type keeps routing single-hop.
        b.HasIndex(e => e.TaskType).IsUnique().HasDatabaseName("ux_routing_rules_task_type");
    }
}
