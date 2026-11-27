using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class PushSessionBindingConfiguration : IEntityTypeConfiguration<PushSessionBinding>
{
    public void Configure(EntityTypeBuilder<PushSessionBinding> builder)
    {
        builder.ToTable("PushSessionBindings");
        builder.HasKey(x => new { x.SubscriptionId, x.SessionId });
        builder.Property(x => x.SessionId).HasMaxLength(StorageLimits.SessionId).UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(x => x.UserId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.HasIndex(x => x.SessionId);
        builder.HasOne<PushSubscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.UserId }).HasPrincipalKey(x => new { x.Id, x.UserId }).OnDelete(DeleteBehavior.Restrict);
    }
}

