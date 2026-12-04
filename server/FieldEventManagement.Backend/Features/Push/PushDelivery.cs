using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushDelivery(AppDbContext database, PushSubscriptions subscriptions, IPushSender sender, Microsoft.Extensions.Options.IOptions<OutboxOptions> options, TimeProvider clock)
{
    /// <summary>Rechecks ACK, session eligibility and lease ownership before sending; provider sends cannot be recalled.</summary>
    public async Task<PushSendResult> SendAsync(NotificationDelivery row, CancellationToken cancellationToken)
    {
        if (await database.UserNotifications.AnyAsync(value => value.Id == row.NotificationId && value.AcknowledgedAtUtc != null, cancellationToken))
            return new(PushOutcome.Suppressed, "acknowledged");
        var subscription = await database.PushSubscriptions.AsNoTracking().SingleAsync(value => value.Id == row.SubscriptionId && value.UserId == row.UserId, cancellationToken);
        if (!subscription.IsEnabled || !await subscriptions.EligibleAsync(subscription.Id, row.UserId, cancellationToken))
            return new(PushOutcome.Suppressed, "no-eligible-binding");
        // ACK/logout can race the external send. Recheck immediately before sending;
        // already in-flight provider work cannot be recalled. Payloads remain generic.
        if (await database.UserNotifications.AnyAsync(value => value.Id == row.NotificationId && value.AcknowledgedAtUtc != null, cancellationToken))
            return new(PushOutcome.Suppressed, "acknowledged");
        var now = clock.GetUtcNow();
        var renewed = await database.NotificationDeliveries.Where(value => value.Id == row.Id && value.Stage == NotificationDeliveryStage.Processing
            && value.LeaseOwner == row.LeaseOwner && value.LeaseExpiresAtUtc > now
            && !database.UserNotifications.Any(notification => notification.Id == row.NotificationId && notification.AcknowledgedAtUtc != null))
            .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.LeaseExpiresAtUtc, now + options.Value.LeaseDuration), cancellationToken);
        if (renewed == 0) return new(PushOutcome.Suppressed, "stale-lease");
        var notification = await database.UserNotifications.AsNoTracking()
            .Where(value => value.Id == row.NotificationId && value.UserId == row.UserId)
            .Select(value => new PushNotification(value.Id, value.EventId)).SingleAsync(cancellationToken);
        var result = await sender.SendAsync(subscription, notification, cancellationToken);
        if (result.Outcome == PushOutcome.Expired)
            await database.PushSubscriptions.Where(value => value.Id == subscription.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.IsEnabled, false), cancellationToken);
        return result;
    }
}
