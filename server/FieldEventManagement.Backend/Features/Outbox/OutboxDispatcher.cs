using System.Text.Json;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Outbox;

public sealed class OutboxDispatcher(AppDbContext database, LiveRecipients recipients, IHubContext<EventHub, IEventClient> hub, OutboxStore store, PushFallback fallback)
{
    private static readonly string[] BroadcastAudiences = ["dispatchers", "technicians-available"];
    public async Task SendAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        if (row.WorkKind == OutboxWorkKind.LiveInvalidation) await SendInvalidationAsync(row, cancellationToken);
        else await SendNotificationAsync(row, cancellationToken);
    }

    private async Task SendInvalidationAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        var target = ResolveAudience(row.Audience);
        var message = JsonSerializer.Deserialize<EventInvalidation>(row.PayloadJson!) ?? throw new JsonException("Missing invalidation.");
        if (target is not null && message.EventId is { } eventId && !await database.Events.AnyAsync(value => value.Id == eventId
            && value.AssignedTechnicianId == target, cancellationToken)) return;
        var connections = await recipients.EligibleAsync(target, cancellationToken, row.Audience == "technicians-available");
        await hub.Clients.Clients(connections).EventInvalidated(message).WaitAsync(cancellationToken);
    }

    private static string? ResolveAudience(string? audience)
    {
        if (audience is null) throw new InvalidOperationException("Unsupported live audience.");
        if (BroadcastAudiences.Contains(audience)) return null;
        if (audience.StartsWith("user:", StringComparison.Ordinal)) return audience["user:".Length..];
        throw new InvalidOperationException("Unsupported live audience.");
    }

    private async Task SendNotificationAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        if (row.AcknowledgementEligibleAtUtc is not null) { await fallback.ScheduleAsync(row, cancellationToken); return; }
        var notification = await database.UserNotifications.AsNoTracking().SingleAsync(value => value.Id == row.NotificationId, cancellationToken);
        var dispatcher = await (from membership in database.UserRoles
                                join role in database.Roles on membership.RoleId equals role.Id
                                where membership.UserId == notification.UserId && role.NormalizedName == IdentityRoles.Normalized.Dispatcher
                                select membership.UserId).AnyAsync(cancellationToken);
        var eventId = dispatcher || await database.Events.AnyAsync(value => value.Id == notification.EventId
            && value.AssignedTechnicianId == notification.UserId, cancellationToken) ? notification.EventId : null;
        var connections = await recipients.EligibleAsync(notification.UserId, cancellationToken);
        if (!await store.PrepareAcknowledgementAsync(row, connections.Length > 0, cancellationToken) || connections.Length == 0) return;
        await hub.Clients.Clients(connections).NotificationReceived(new(notification.Id, eventId,
            notification.Kind, notification.Title, notification.Message, notification.CreatedAtUtc)).WaitAsync(cancellationToken);
    }
}
