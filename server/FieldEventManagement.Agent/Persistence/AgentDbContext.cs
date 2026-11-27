using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FieldEventManagement.Agent.Persistence;

public sealed class AgentDbContext(DbContextOptions<AgentDbContext> options) : DbContext(options)
{
    public DbSet<QueueAudit> QueueAudits => Set<QueueAudit>();
    public DbSet<QueuedEvent> QueuedEvents => Set<QueuedEvent>();
    public DbSet<IngestionReceipt> IngestionReceipts => Set<IngestionReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgentDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();

    private void AdvanceVersions()
    {
        foreach (var entry in ChangeTracker.Entries<QueuedEvent>().Where(entry => entry.State == EntityState.Modified))
            entry.Entity.Version = Guid.NewGuid();
        if (ChangeTracker.Entries<QueueAudit>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Queue audit history is append-only.");
        if (ChangeTracker.Entries<IngestionReceipt>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Ingestion receipts must survive queue cleanup and cannot be changed.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}

public sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero));
