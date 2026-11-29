using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class AssignmentRequestConfiguration : IEntityTypeConfiguration<AssignmentRequest>
{
    public void Configure(EntityTypeBuilder<AssignmentRequest> builder)
    {
        builder.ToTable("AssignmentRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TechnicianId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(x => x.DecidedByUserId).HasMaxLength(EventLimits.UserId);
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.EventId, x.TechnicianId }).IsUnique().HasFilter("[Status] = 1");
        builder.HasIndex(x => new { x.Status, x.RequestedAtUtc });
        builder.HasOne<FieldEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssignmentRequestStatusLookup>().WithMany().HasForeignKey(x => x.Status).OnDelete(DeleteBehavior.Restrict);
    }
}

