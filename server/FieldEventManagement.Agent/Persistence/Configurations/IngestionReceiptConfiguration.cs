using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Agent.Persistence.Configurations;

public sealed class IngestionReceiptConfiguration : IEntityTypeConfiguration<IngestionReceipt>
{
    public void Configure(EntityTypeBuilder<IngestionReceipt> builder)
    {
        builder.ToTable("IngestionReceipts", table =>
        {
            table.HasCheckConstraint("CK_Receipt_Source", $"length(SourceId) BETWEEN 1 AND {IngestionLimits.SourceId} AND SourceId = trim(SourceId)");
            table.HasCheckConstraint("CK_Receipt_External", $"length(ExternalEventId) BETWEEN 1 AND {IngestionLimits.ExternalEventId} AND ExternalEventId = trim(ExternalEventId)");
            table.HasCheckConstraint("CK_Receipt_Hash", $"length(PayloadHash) = {IngestionLimits.Hash}");
        });
        builder.HasKey(receipt => receipt.MessageId);
        builder.Property(receipt => receipt.MessageId).ValueGeneratedNever();
        builder.HasAlternateKey(receipt => new { receipt.MessageId, receipt.SourceId, receipt.ExternalEventId });
        builder.Property(receipt => receipt.SourceId).HasMaxLength(IngestionLimits.SourceId).UseCollation("BINARY");
        builder.Property(receipt => receipt.ExternalEventId).HasMaxLength(IngestionLimits.ExternalEventId).UseCollation("BINARY");
        builder.Property(receipt => receipt.PayloadHash).HasMaxLength(IngestionLimits.Hash);
        builder.HasIndex(receipt => new { receipt.SourceId, receipt.ExternalEventId }).IsUnique();
    }
}
