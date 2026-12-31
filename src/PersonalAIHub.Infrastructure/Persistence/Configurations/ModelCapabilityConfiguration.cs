using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalAIHub.Domain.Routing;

namespace PersonalAIHub.Infrastructure.Persistence.Configurations;

internal sealed class ModelCapabilityConfiguration : IEntityTypeConfiguration<ModelCapability>
{
    public void Configure(EntityTypeBuilder<ModelCapability> builder)
    {
        builder.ToTable("model_capabilities");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").HasConversion(id => id.Value, v => new ModelCapabilityId(v));
        builder.Property(c => c.Provider).HasColumnName("provider").HasMaxLength(50).IsRequired();
        builder.Property(c => c.ModelName).HasColumnName("model_name").HasMaxLength(200).IsRequired();
        builder.Property(c => c.Capability).HasColumnName("capability").HasMaxLength(50).HasConversion<string>().IsRequired();
        builder.Property(c => c.MaxContextTokens).HasColumnName("max_context_tokens");
        builder.Property(c => c.CostPer1kInputTokens).HasColumnName("cost_per_1k_input_tokens").HasPrecision(10, 6);
        builder.Property(c => c.CostPer1kOutputTokens).HasColumnName("cost_per_1k_output_tokens").HasPrecision(10, 6);
        builder.Property(c => c.AvgLatencyMs).HasColumnName("avg_latency_ms");
        builder.Property(c => c.Enabled).HasColumnName("enabled").HasDefaultValue(true).IsRequired();
        builder.HasIndex(c => new { c.Provider, c.ModelName, c.Capability }).IsUnique();
    }
}
