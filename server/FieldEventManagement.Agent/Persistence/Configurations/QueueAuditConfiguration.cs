using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Agent.Persistence.Configurations;

public sealed class QueueAuditConfiguration : IEntityTypeConfiguration<QueueAudit>
{
    public void Configure(EntityTypeBuilder<QueueAudit> builder)
    {
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Action).HasMaxLength(128);
        builder.Property(value => value.Actor).HasMaxLength(128);
        builder.Property(value => value.ErrorCode).HasMaxLength(128);
        builder.HasIndex(value => new { value.MessageId, value.AtUtc, value.Id });
        builder.HasOne<IngestionReceipt>().WithMany().HasForeignKey(value => value.MessageId).OnDelete(DeleteBehavior.Restrict);
    }
}
