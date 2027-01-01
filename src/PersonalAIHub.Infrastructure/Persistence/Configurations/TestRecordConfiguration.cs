using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalAIHub.Domain.TestRecords;

namespace PersonalAIHub.Infrastructure.Persistence.Configurations;

internal sealed class TestRecordConfiguration : IEntityTypeConfiguration<TestRecord>
{
    public void Configure(EntityTypeBuilder<TestRecord> builder)
    {
        builder.ToTable("test_records");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").HasConversion(id => id.Value, v => new TestRecordId(v));
        builder.Property(r => r.Text).HasColumnName("text").HasMaxLength(TestRecord.MaxTextLength).IsRequired();
        builder.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();
    }
}
