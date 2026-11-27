using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class AgentSourceGrantConfiguration : IEntityTypeConfiguration<AgentSourceGrant>
{
    public void Configure(EntityTypeBuilder<AgentSourceGrant> builder)
    {
        builder.ToTable("AgentSourceGrants");
        builder.HasKey(x => new { x.AgentClientId, x.SourceId });
        builder.Property(x => x.AgentClientId).HasMaxLength(StorageLimits.ClientId).UseCollation(StorageLimits.IdentifierCollation);
        builder.Property(x => x.SourceId).HasMaxLength(IngestionLimits.SourceId).UseCollation(StorageLimits.IdentifierCollation);
        // The store entity key differs from its OAuth ClientId. Inherit the key's provider mapping.
        builder.Property(x => x.ApplicationId).IsRequired();
        builder.HasOne<EventSource>().WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}

