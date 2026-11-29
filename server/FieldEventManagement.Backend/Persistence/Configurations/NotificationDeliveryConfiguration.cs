using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries", table => table.HasCheckConstraint("CK_NotificationDeliveries_Attempts", "[Attempts] >= 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(x => x.Stage).HasConversion<int>();
        builder.Property(x => x.LastErrorCode).HasMaxLength(StorageLimits.ErrorCode);
        builder.Property(x => x.LeaseOwner).HasMaxLength(StorageLimits.LeaseOwner);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.NotificationId, x.SubscriptionId }).IsUnique();
        builder.HasIndex(x => new { x.Stage, x.NextAttemptAtUtc });
        builder.HasOne<UserNotification>().WithMany().HasForeignKey(x => new { x.NotificationId, x.UserId }).HasPrincipalKey(x => new { x.Id, x.UserId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PushSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.UserId }).HasPrincipalKey(x => new { x.Id, x.UserId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<NotificationDeliveryStageLookup>().WithMany().HasForeignKey(x => x.Stage).OnDelete(DeleteBehavior.Restrict);
    }
}

