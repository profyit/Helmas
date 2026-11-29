using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", table =>
        {
            table.HasCheckConstraint("CK_OutboxMessages_WorkKind", "([WorkKind] = 1 AND [NotificationId] IS NOT NULL) OR ([WorkKind] = 2 AND [NotificationId] IS NULL)");
            table.HasCheckConstraint("CK_OutboxMessages_Attempts", "[Attempts] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.WorkKind).HasConversion<int>();
        builder.Property(x => x.Stage).HasConversion<int>();
        builder.Property(x => x.Audience).HasMaxLength(StorageLimits.Audience);
        builder.Property(x => x.PayloadJson).HasMaxLength(StorageLimits.InvalidationPayload);
        builder.Property(x => x.LeaseOwner).HasMaxLength(StorageLimits.LeaseOwner);
        builder.Property(x => x.LastErrorCode).HasMaxLength(StorageLimits.ErrorCode);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.NotificationId).IsUnique().HasFilter("[NotificationId] IS NOT NULL");
        builder.HasIndex(x => new { x.Stage, x.NextAttemptAtUtc, x.LeaseExpiresAtUtc });
        builder.HasOne<UserNotification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OutboxWorkKindLookup>().WithMany().HasForeignKey(x => x.WorkKind).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OutboxStageLookup>().WithMany().HasForeignKey(x => x.Stage).OnDelete(DeleteBehavior.Restrict);
    }
}

