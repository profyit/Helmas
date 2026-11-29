using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    /// Consecutive transient SQL failures allowed per operation. Runtime and design-time
    /// option setup must share one value so migrations behave like the running host.
    public const int ExecutionRetryCount = 3;

    public DbSet<FieldEvent> Events => Set<FieldEvent>();
    public DbSet<EventHistory> EventHistory => Set<EventHistory>();
    public DbSet<EventComment> EventComments => Set<EventComment>();
    public DbSet<EventSource> EventSources => Set<EventSource>();
    public DbSet<AgentSourceGrant> AgentSourceGrants => Set<AgentSourceGrant>();
    public DbSet<AssignmentRequest> AssignmentRequests => Set<AssignmentRequest>();
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<PushSessionBinding> PushSessionBindings => Set<PushSessionBinding>();
    public DbSet<CommandReceipt> CommandReceipts => Set<CommandReceipt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        builder.Entity<IdentityRole>().Property(role => role.Id).HasMaxLength(EventLimits.UserId);
        builder.Entity<IdentityUserLogin<string>>().Property(login => login.LoginProvider).HasMaxLength(EventLimits.UserId);
        builder.Entity<IdentityUserLogin<string>>().Property(login => login.ProviderKey).HasMaxLength(EventLimits.UserId);
        builder.Entity<IdentityUserToken<string>>().Property(token => token.LoginProvider).HasMaxLength(EventLimits.UserId);
        builder.Entity<IdentityUserToken<string>>().Property(token => token.Name).HasMaxLength(EventLimits.UserId);
        ConfigureLookup<EventStatusLookup, EventStatus>(builder, "EventStatuses");
        ConfigureLookup<EventPriorityLookup, EventPriority>(builder, "EventPriorities");
        ConfigureLookup<EventActionLookup, EventAction>(builder, "EventActions");
        ConfigureLookup<AuditActorTypeLookup, AuditActorType>(builder, "AuditActorTypes");
        ConfigureLookup<EventCommandKindLookup, EventCommandKind>(builder, "EventCommandKinds");
        ConfigureLookup<CommandResultCodeLookup, CommandResultCode>(builder, "CommandResultCodes");
        ConfigureLookup<AssignmentRequestStatusLookup, AssignmentRequestStatus>(builder, "AssignmentRequestStatuses");
        ConfigureLookup<NotificationKindLookup, NotificationKind>(builder, "NotificationKinds");
        ConfigureLookup<OutboxWorkKindLookup, OutboxWorkKind>(builder, "OutboxWorkKinds");
        ConfigureLookup<OutboxStageLookup, OutboxStage>(builder, "OutboxStages");
        ConfigureLookup<NotificationDeliveryStageLookup, NotificationDeliveryStage>(builder, "NotificationDeliveryStages");
    }

    /// <summary>
    /// Reference table for a finite classification: fact tables keep the numeric enum
    /// value and reference it, so reports join the row for code/display text while API
    /// responses continue to carry only the number. Rows are seeded from the enum, so
    /// the stored vocabulary cannot drift from the code.
    /// </summary>
    private static void ConfigureLookup<TEntity, TEnum>(ModelBuilder builder, string table)
        where TEntity : LookupRow<TEnum>, new() where TEnum : struct, Enum
    {
        var lookup = builder.Entity<TEntity>();
        lookup.ToTable(table);
        lookup.HasKey(row => row.Id);
        lookup.Property(row => row.Id).HasConversion<int>();
        lookup.Property(row => row.Code).HasMaxLength(StorageLimits.LookupCode).IsRequired();
        lookup.Property(row => row.DisplayName).HasMaxLength(StorageLimits.LookupDisplayName).IsRequired();
        lookup.HasIndex(row => row.Code).IsUnique();
        lookup.HasData(Enum.GetValues<TEnum>().Select(value => new TEntity
        {
            Id = value,
            Code = value.ToString(),
            DisplayName = value.ToString()
        }));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTimeOffset>().HavePrecision(7);

    private void EnforceAppendOnlyHistory()
    {
        if (ChangeTracker.Entries().Any(entry => (entry.Entity is Domain.Events.EventHistory or EventComment)
            && (entry.State is EntityState.Modified or EntityState.Deleted)))
            throw new InvalidOperationException("Event history and comments are append-only.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAppendOnlyHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAppendOnlyHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
