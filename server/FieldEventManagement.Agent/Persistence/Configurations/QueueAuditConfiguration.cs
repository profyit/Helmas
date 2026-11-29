using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Agent.Persistence.Configurations;

public sealed class QueueAuditConfiguration : IEntityTypeConfiguration<QueueAudit>
{
    public void Configure(EntityTypeBuilder<QueueAudit> builder)
    {
        builder.ToTable("QueueAudits", table => table.HasCheckConstraint("CK_QueueAudits_Action", "Action BETWEEN 1 AND 5"));
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Action).HasConversion<int>();
        builder.Property(value => value.Actor).HasMaxLength(128);
        builder.Property(value => value.ErrorCode).HasMaxLength(128);
        builder.HasIndex(value => new { value.MessageId, value.AtUtc, value.Id });
        builder.HasOne<IngestionReceipt>().WithMany().HasForeignKey(value => value.MessageId).OnDelete(DeleteBehavior.Restrict);
    }
}
