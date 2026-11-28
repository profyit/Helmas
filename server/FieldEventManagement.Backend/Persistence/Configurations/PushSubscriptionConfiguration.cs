using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.UserId });
        builder.Property(x => x.UserId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(x => x.DeviceId).HasMaxLength(StorageLimits.DeviceId).IsRequired();
        builder.Property(x => x.Endpoint).HasMaxLength(StorageLimits.ProtectedPushEndpoint).IsRequired();
        builder.Property(x => x.EndpointHash).HasMaxLength(IngestionLimits.Hash).IsUnicode(false).IsRequired().UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(x => x.P256dh).HasMaxLength(StorageLimits.ProtectedPushKey).IsRequired();
        builder.Property(x => x.Auth).HasMaxLength(StorageLimits.ProtectedPushKey).IsRequired();
        builder.HasIndex(x => x.EndpointHash).IsUnique();
        builder.HasIndex(x => x.UserId);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

