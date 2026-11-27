using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEventManagement.Backend.Persistence.Configurations;

public sealed class CommandReceiptConfiguration : IEntityTypeConfiguration<CommandReceipt>
{
    public void Configure(EntityTypeBuilder<CommandReceipt> builder)
    {
        builder.ToTable("CommandReceipts");
        builder.HasAlternateKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("NEWID()");
        builder.HasKey(x => new { x.ActorUserId, x.OperationId });
        builder.Property(x => x.ActorUserId).HasMaxLength(EventLimits.UserId);
        builder.Property(x => x.CommandKind).HasMaxLength(StorageLimits.CommandKind).IsRequired();
        builder.Property(x => x.RequestHash).HasMaxLength(IngestionLimits.Hash).IsUnicode(false).IsRequired();
        builder.Property(x => x.ResultCode).HasMaxLength(StorageLimits.ResultCode).IsRequired();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

