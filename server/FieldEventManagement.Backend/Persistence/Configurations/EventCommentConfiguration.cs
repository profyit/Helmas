using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class EventCommentConfiguration : IEntityTypeConfiguration<EventComment>
{
    public void Configure(EntityTypeBuilder<EventComment> builder)
    {
        builder.ToTable("EventComments");
        builder.HasKey(value => value.Id);
        builder.Property(value => value.Id).ValueGeneratedNever();
        builder.Property(value => value.AuthorUserId).HasMaxLength(EventLimits.UserId).IsRequired();
        builder.Property(value => value.Text).HasMaxLength(EventLimits.Comment).IsRequired();
        builder.HasIndex(value => new { value.EventId, value.CreatedAtUtc, value.Id });
        builder.HasOne<AppUser>().WithMany().HasForeignKey(value => value.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
