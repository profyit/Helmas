using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class FieldEventConfiguration : IEntityTypeConfiguration<FieldEvent>
{
    public void Configure(EntityTypeBuilder<FieldEvent> builder)
    {
        builder.ToTable("Events", table =>
        {
            table.HasCheckConstraint("CK_Events_Assignment", "([Status] = 1 AND [AssignedTechnicianId] IS NULL) OR ([Status] IN (2,3,4,5) AND [AssignedTechnicianId] IS NOT NULL) OR [Status] = 6");
            table.HasCheckConstraint("CK_Events_Coordinates", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
        });
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Id).ValueGeneratedNever();
        builder.Property(value => value.SourceId).HasMaxLength(IngestionLimits.SourceId).IsRequired().UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(value => value.ExternalEventId).HasMaxLength(IngestionLimits.ExternalEventId).IsRequired().UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(value => value.PayloadHash).HasMaxLength(IngestionLimits.Hash).IsUnicode(false).IsRequired();
        builder.Property(value => value.Type).HasMaxLength(IngestionLimits.Type).IsRequired();
        builder.Property(value => value.Title).HasMaxLength(IngestionLimits.Title).IsRequired();
        builder.Property(value => value.Description).HasMaxLength(IngestionLimits.Description);
        builder.Property(value => value.LocationLabel).HasMaxLength(IngestionLimits.LocationLabel);
        builder.Property(value => value.Latitude).HasPrecision(9, 6);
        builder.Property(value => value.Longitude).HasPrecision(9, 6);
        builder.Property(value => value.Priority).HasConversion<int>();
        builder.Property(value => value.Status).HasConversion<int>();
        builder.Property(value => value.AssignedTechnicianId).HasMaxLength(EventLimits.UserId);
        builder.Property(value => value.RowVersion).IsRowVersion();
        builder.HasIndex(value => value.MessageId).IsUnique();
        builder.HasIndex(value => new { value.SourceId, value.ExternalEventId }).IsUnique();
        builder.HasIndex(value => new { value.Status, value.UpdatedAtUtc });
        builder.HasIndex(value => new { value.AssignedTechnicianId, value.Status, value.UpdatedAtUtc });
        builder.HasOne<EventSource>().WithMany().HasForeignKey(value => value.SourceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(value => value.AssignedTechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventStatusLookup>().WithMany().HasForeignKey(value => value.Status).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EventPriorityLookup>().WithMany().HasForeignKey(value => value.Priority).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(value => value.History).WithOne().HasForeignKey(value => value.EventId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(value => value.History).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(value => value.Comments).WithOne().HasForeignKey(value => value.EventId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(value => value.Comments).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
