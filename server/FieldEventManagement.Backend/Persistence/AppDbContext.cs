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
