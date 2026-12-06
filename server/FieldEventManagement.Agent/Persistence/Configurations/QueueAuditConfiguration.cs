using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Agent.Persistence.Configurations;

public sealed class QueueAuditConfiguration : IEntityTypeConfiguration<QueueAudit>
{
    public void Configure(EntityTypeBuilder<QueueAudit> builder)
    {
        builder.ToTable("QueueAudits");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Action).HasConversion<int>();
        builder.Property(value => value.Actor).HasMaxLength(AgentStorageLimits.Actor);
        builder.Property(value => value.ErrorCode).HasMaxLength(AgentStorageLimits.ErrorCode);
        builder.HasIndex(value => new { value.MessageId, value.AtUtc, value.Id });
        builder.HasOne<IngestionReceipt>().WithMany().HasForeignKey(value => value.MessageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QueueAuditActionLookup>().WithMany().HasForeignKey(value => value.Action).OnDelete(DeleteBehavior.Restrict);
    }
}
