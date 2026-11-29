using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class EventHistoryConfiguration : IEntityTypeConfiguration<EventHistory>
{
    public void Configure(EntityTypeBuilder<EventHistory> builder)
    {
        builder.ToTable("EventHistory");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Id).ValueGeneratedNever();
        builder.Property(value => value.Action).HasConversion<int>();
        builder.Property(value => value.ActorType).HasConversion<int>();
        builder.Property(value => value.OldStatus).HasConversion<int>();
        builder.Property(value => value.NewStatus).HasConversion<int>();
        builder.Property(value => value.OldPriority).HasConversion<int>();
        builder.Property(value => value.NewPriority).HasConversion<int>();
        builder.Property(value => value.ActorId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(value => value.OldTechnicianId).HasMaxLength(EventLimits.UserId);
        builder.Property(value => value.NewTechnicianId).HasMaxLength(EventLimits.UserId);
        builder.Property(value => value.Reason).HasMaxLength(EventLimits.Reason);
        builder.HasIndex(value => new { value.EventId, value.CreatedAtUtc, value.Id });
        builder.HasOne<EventActionLookup>().WithMany().HasForeignKey(value => value.Action).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AuditActorTypeLookup>().WithMany().HasForeignKey(value => value.ActorType).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventStatusLookup>().WithMany().HasForeignKey(value => value.OldStatus).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventStatusLookup>().WithMany().HasForeignKey(value => value.NewStatus).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventPriorityLookup>().WithMany().HasForeignKey(value => value.OldPriority).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventPriorityLookup>().WithMany().HasForeignKey(value => value.NewPriority).OnDelete(DeleteBehavior.Restrict);
    }
}
