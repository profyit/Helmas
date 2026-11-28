using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushFallback(AppDbContext database, TimeProvider clock)
{
    public async Task ScheduleAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        var notification = await database.UserNotifications.AsNoTracking().SingleAsync(value => value.Id == row.NotificationId, cancellationToken);
        var subscriptions = await database.PushSubscriptions.AsNoTracking().Where(value => value.UserId == notification.UserId && value.IsEnabled)
            .Select(value => value.Id).ToArrayAsync(cancellationToken);
        var ids = subscriptions.ToDictionary(id => id, _ => Guid.CreateVersion7(clock.GetUtcNow()));
        await database.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            database.ChangeTracker.Clear();
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var now = clock.GetUtcNow();
            var fenced = await database.OutboxMessages.Where(value => value.Id == row.Id && value.Stage == OutboxStage.Processing
                && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.Completed)
                    .SetProperty(value => value.ProcessedAtUtc, now).SetProperty(value => value.LeaseOwner, (string?)null)
                    .SetProperty(value => value.LeaseExpiresAtUtc, (DateTimeOffset?)null), cancellationToken);
            if (fenced == 0) return;
            if (!await database.UserNotifications.AnyAsync(value => value.Id == notification.Id && value.AcknowledgedAtUtc != null, cancellationToken))
                foreach (var id in subscriptions)
                    if (!await database.NotificationDeliveries.AnyAsync(value => value.NotificationId == notification.Id && value.SubscriptionId == id, cancellationToken))
                        database.NotificationDeliveries.Add(new() { Id = ids[id], NotificationId = notification.Id, SubscriptionId = id, UserId = notification.UserId, NextAttemptAtUtc = now });
            await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
        });
    }
}
