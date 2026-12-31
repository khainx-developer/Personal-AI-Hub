using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Infrastructure.Persistence.Configurations;

internal sealed class RoutingRuleConfiguration : IEntityTypeConfiguration<RoutingRule>
{
    public void Configure(EntityTypeBuilder<RoutingRule> builder)
    {
        builder.ToTable("routing_rules");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").HasConversion(id => id.Value, v => new RoutingRuleId(v));
        builder.Property(r => r.TaskType).HasColumnName("task_type").HasMaxLength(50).HasConversion<string>().IsRequired();
        builder.Property(r => r.Provider).HasColumnName("default_provider").HasMaxLength(50).IsRequired();
        builder.Property(r => r.ModelName).HasColumnName("default_model").HasMaxLength(200);
        builder.Property(r => r.CloudAllowed).HasColumnName("cloud_allowed").HasDefaultValue(false).IsRequired();
        builder.Property(r => r.ComplexityThresholdOverride).HasColumnName("complexity_threshold_override").HasColumnType("jsonb");
        builder.Property(r => r.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()").IsRequired();
        builder.HasIndex(r => r.TaskType).IsUnique();
    }
}
