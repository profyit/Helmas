using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class EventSourceConfiguration : IEntityTypeConfiguration<EventSource>
{
    public void Configure(EntityTypeBuilder<EventSource> builder)
    {
        builder.ToTable("EventSources");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasMaxLength(IngestionLimits.SourceId).UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(x => x.DisplayName).HasMaxLength(IngestionLimits.Title).IsRequired();
    }
}

