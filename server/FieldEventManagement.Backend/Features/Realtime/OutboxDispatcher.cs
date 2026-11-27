using System.Text.Json;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Realtime;

public sealed class OutboxDispatcher(AppDbContext database, LiveRecipients recipients, IHubContext<EventHub, IEventClient> hub)
{
    public async Task SendAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        if (row.WorkKind == OutboxWorkKind.LiveInvalidation)
        {
            if (row.Audience != "dispatchers") throw new InvalidOperationException("Unsupported live audience.");
            var message = JsonSerializer.Deserialize<EventInvalidation>(row.PayloadJson!) ?? throw new JsonException("Missing invalidation.");
            var connections = await recipients.EligibleAsync(null, cancellationToken);
            await hub.Clients.Clients(connections).EventInvalidated(message).WaitAsync(cancellationToken);
        }
        else
        {
            var notification = await database.UserNotifications.AsNoTracking().SingleAsync(value => value.Id == row.NotificationId, cancellationToken);
            var connections = await recipients.EligibleAsync(notification.UserId, cancellationToken);
            await hub.Clients.Clients(connections).NotificationReceived(new(notification.Id, notification.EventId,
                notification.Kind.ToString(), notification.Title, notification.Message, notification.CreatedAtUtc)).WaitAsync(cancellationToken);
        }
    }
}
