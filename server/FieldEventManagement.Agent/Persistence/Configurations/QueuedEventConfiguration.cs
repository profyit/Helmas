using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Agent.Persistence.Configurations;

public sealed class QueuedEventConfiguration : IEntityTypeConfiguration<QueuedEvent>
{
    private const int LeaseOwnerLength = 128;
    private const int ErrorCodeLength = 128;

    public void Configure(EntityTypeBuilder<QueuedEvent> builder)
    {
        builder.ToTable("QueuedEvents", table =>
        {
            table.HasCheckConstraint("CK_Queue_Attempts", "Attempts >= 0");
            table.HasCheckConstraint("CK_Queue_Payload", "PayloadBytes > 0 AND PayloadBytes = length(CAST(PayloadJson AS BLOB))");
            table.HasCheckConstraint("CK_Queue_Lease", "(Status = 2 AND LeaseOwner IS NOT NULL AND LeaseExpiresAtUtc IS NOT NULL) OR (Status <> 2 AND LeaseOwner IS NULL AND LeaseExpiresAtUtc IS NULL)");
        });
        builder.HasKey(item => item.MessageId);
        builder.Property(item => item.MessageId).ValueGeneratedNever();
        builder.Property(item => item.SourceId).HasMaxLength(IngestionLimits.SourceId).UseCollation("BINARY");
        builder.Property(item => item.ExternalEventId).HasMaxLength(IngestionLimits.ExternalEventId).UseCollation("BINARY");
        builder.Property(item => item.Status).HasConversion<int>();
        builder.Property(item => item.LeaseOwner).HasMaxLength(LeaseOwnerLength);
        builder.Property(item => item.LastErrorCode).HasMaxLength(ErrorCodeLength);
        builder.Property(item => item.Version).IsConcurrencyToken();
        builder.HasIndex(item => new { item.Status, item.NextAttemptAtUtc, item.LeaseExpiresAtUtc });
        builder.HasOne<IngestionReceipt>().WithMany().HasForeignKey(item => new { item.MessageId, item.SourceId, item.ExternalEventId })
            .HasPrincipalKey(receipt => new { receipt.MessageId, receipt.SourceId, receipt.ExternalEventId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QueueStatusLookup>().WithMany().HasForeignKey(item => item.Status).OnDelete(DeleteBehavior.Restrict);
    }
}
