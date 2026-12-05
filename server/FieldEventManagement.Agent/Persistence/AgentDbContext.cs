using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FieldEventManagement.Agent.Persistence;

public sealed class AgentDbContext(DbContextOptions<AgentDbContext> options) : DbContext(options)
{
    public DbSet<QueueAudit> QueueAudits => Set<QueueAudit>();
    public DbSet<QueuedEvent> QueuedEvents => Set<QueuedEvent>();
    public DbSet<IngestionReceipt> IngestionReceipts => Set<IngestionReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgentDbContext).Assembly);
        ConfigureLookup<QueueStatusLookup, QueueStatus>(modelBuilder, "QueueStatuses");
        ConfigureLookup<QueueAuditActionLookup, QueueAuditAction>(modelBuilder, "QueueAuditActions");
    }

    /// <summary>
    /// Reference table for a finite classification: queue rows keep the numeric enum
    /// value and reference it, so reports join the row for code/display text while API
    /// responses continue to carry only the number. Rows are seeded from the enum, so
    /// the stored vocabulary cannot drift from the code.
    /// </summary>
    private static void ConfigureLookup<TEntity, TEnum>(ModelBuilder modelBuilder, string table)
        where TEntity : LookupRow<TEnum>, new() where TEnum : struct, Enum
    {
        const int textLength = 64;
        var lookup = modelBuilder.Entity<TEntity>();
        lookup.ToTable(table);
        lookup.HasKey(row => row.Id);
        lookup.Property(row => row.Id).HasConversion<int>();
        lookup.Property(row => row.Code).HasMaxLength(textLength).IsRequired();
        lookup.Property(row => row.DisplayName).HasMaxLength(textLength).IsRequired();
        lookup.HasIndex(row => row.Code).IsUnique();
        lookup.HasData(Enum.GetValues<TEnum>().Select(value => new TEntity
        {
            Id = value,
            Code = value.ToString(),
            DisplayName = value.ToString()
        }));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();

    private void AdvanceVersions()
    {
        foreach (var entry in ChangeTracker.Entries<QueuedEvent>().Where(entry => entry.State == EntityState.Modified))
            entry.Entity.Version = Guid.NewGuid();
        EnsureAppendOnly<QueueAudit>("Queue audit history is append-only.");
        EnsureAppendOnly<IngestionReceipt>("Ingestion receipts must survive queue cleanup and cannot be changed.");
    }

    private void EnsureAppendOnly<TEntity>(string message) where TEntity : class
    {
        if (ChangeTracker.Entries<TEntity>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException(message);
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
