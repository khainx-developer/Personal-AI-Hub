using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PersonalAIHub.Infrastructure.Gateway;

internal sealed class ModelCapabilityConfiguration : IEntityTypeConfiguration<ModelCapabilityEntity>
{
    public void Configure(EntityTypeBuilder<ModelCapabilityEntity> b)
    {
        b.ToTable("model_capabilities");
        b.HasKey(e => e.Id);
        b.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(50).IsRequired();
        b.Property(e => e.ModelName).HasColumnName("model_name").HasMaxLength(200).IsRequired();
        b.Property(e => e.Capability).HasColumnName("capability").HasMaxLength(50).IsRequired();
        b.Property(e => e.MaxContextTokens).HasColumnName("max_context_tokens");
        b.Property(e => e.AvgLatencyMs).HasColumnName("avg_latency_ms");
        b.Property(e => e.Enabled).HasColumnName("enabled").IsRequired();
        // Leading (provider, model_name) prefix also serves the router's model lookup.
        b.HasIndex(e => new { e.Provider, e.ModelName, e.Capability }).IsUnique()
            .HasDatabaseName("ux_model_capabilities_provider_model_capability");
    }
}
