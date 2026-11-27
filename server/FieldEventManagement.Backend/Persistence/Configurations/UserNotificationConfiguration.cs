using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.ToTable("UserNotifications", table => table.HasCheckConstraint("CK_UserNotifications_Kind", "[Kind] BETWEEN 1 AND 8"));
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.UserId });
        builder.Property(x => x.UserId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(x => x.Kind).HasConversion<int>();
        builder.Property(x => x.Title).HasMaxLength(IngestionLimits.Title).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(StorageLimits.NotificationMessage).IsRequired();
        builder.HasIndex(x => new { x.OperationId, x.UserId, x.Kind }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.CreatedAtUtc, x.Id });
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FieldEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
    }
}

