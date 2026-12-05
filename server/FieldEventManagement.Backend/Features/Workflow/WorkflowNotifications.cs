using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class WorkflowNotifications(AppDbContext database, TimeProvider clock)
{
    public async Task AddAsync(CommandContext context, string? oldTechnician, EventStatus oldStatus, CancellationToken cancellationToken)
    {
        var notices = await RecipientsAsync(context, oldTechnician, cancellationToken);
        foreach (var (user, kind) in notices.Where(notice => notice.User != context.Request.Actor.UserId))
            AddNotification(context, user, kind);
        AddInvalidations(context, oldTechnician, oldStatus);
    }

    // Recipient policy runs inside the command transaction, including tracked request decisions.
    private async Task<HashSet<(string User, NotificationKind Kind)>> RecipientsAsync(CommandContext context, string? oldTechnician, CancellationToken cancellationToken)
    {
        var dispatchers = await (from user in database.Users
                                 join membership in database.UserRoles on user.Id equals membership.UserId
                                 join role in database.Roles on membership.RoleId equals role.Id
                                 where user.IsEnabled && role.NormalizedName == IdentityRoles.Normalized.Dispatcher
                                 select user.Id).Distinct().ToArrayAsync(cancellationToken);
        var notices = new HashSet<(string User, NotificationKind Kind)>();
        if (oldTechnician != context.Value.AssignedTechnicianId)
            AddAssignmentRecipients(notices, oldTechnician, context.Value.AssignedTechnicianId);
        else
            AddActorRecipients(notices, context, dispatchers);
        AddRequestDecisions(notices);
        return notices;
    }

    private void AddRequestDecisions(HashSet<(string User, NotificationKind Kind)> notices)
    {
        foreach (var entry in database.ChangeTracker.Entries<AssignmentRequest>().Where(entry => entry.State == EntityState.Modified))
            if (entry.Entity.Status is AssignmentRequestStatus.Approved or AssignmentRequestStatus.Rejected)
                notices.Add((entry.Entity.TechnicianId, NotificationKind.RequestDecided));
    }

    private static void AddAssignmentRecipients(HashSet<(string User, NotificationKind Kind)> notices, string? previous, string? current)
    {
        if (previous is not null) notices.Add((previous, NotificationKind.EventRemoved));
        if (current is not null) notices.Add((current, NotificationKind.AssignmentChanged));
    }

    private static void AddActorRecipients(HashSet<(string User, NotificationKind Kind)> notices, CommandContext context, string[] dispatchers)
    {
        var kind = ActorNotification(context.Request.Actor.Role, context.Request.Command.Kind);
        if (kind is not { } notificationKind) return;
        if (context.Request.Actor.Role == ActorRole.Technician)
        {
            notices.UnionWith(dispatchers.Select(dispatcher => (dispatcher, notificationKind)));
        }
        else if (context.Value.AssignedTechnicianId is { } technician)
        {
            notices.Add((technician, notificationKind));
        }
    }

    private static NotificationKind? ActorNotification(ActorRole role, EventCommandKind command) => role switch
    {
        ActorRole.Technician => TechnicianNotification(command),
        ActorRole.Dispatcher => DispatcherNotification(command),
        _ => null
    };

    private static NotificationKind? TechnicianNotification(EventCommandKind command) =>
        command switch
        {
            EventCommandKind.AddComment => NotificationKind.CommentAdded,
            EventCommandKind.CreateRequest => NotificationKind.AssignmentRequested,
            EventCommandKind.Transition => NotificationKind.StatusChanged,
            _ => (NotificationKind?)null
        };

    private static NotificationKind? DispatcherNotification(EventCommandKind command) =>
        command switch
        {
            EventCommandKind.AddComment => NotificationKind.CommentAdded,
            EventCommandKind.ChangePriority => NotificationKind.PriorityChanged,
            EventCommandKind.Transition => NotificationKind.StatusChanged,
            _ => (NotificationKind?)null
        };

    private void AddNotification(CommandContext context, string user, NotificationKind kind)
    {
        var identifier = context.Ids.Notification(user, kind);
        var notification = new UserNotification
        {
            Id = identifier.Notification,
            UserId = user,
            EventId = kind == NotificationKind.EventRemoved ? null : context.Value.Id,
            Kind = kind,
            OperationId = context.Request.Command.OperationId,
            CommandReceiptId = context.Ids.ReceiptId,
            Title = "Field event update",
            Message = kind == NotificationKind.EventRemoved ? "An event is no longer assigned to you." : "A field event was updated.",
            CreatedAtUtc = clock.GetUtcNow()
        };
        database.UserNotifications.Add(notification);
        database.OutboxMessages.Add(new()
        {
            Id = identifier.Outbox,
            WorkKind = OutboxWorkKind.NotificationDelivery,
            NotificationId = notification.Id,
            OperationId = context.Request.Command.OperationId,
            NextAttemptAtUtc = clock.GetUtcNow()
        });
    }

    private void AddInvalidations(CommandContext context, string? oldTechnician, EventStatus oldStatus)
    {
        var value = context.Value;
        var ids = context.Ids;
        var operation = context.Request.Command.OperationId;
        AddInvalidation(ids.DispatcherInvalidationId, "dispatchers", value.Id, operation);
        foreach (var user in new[] { oldTechnician, value.AssignedTechnicianId }.OfType<string>().Distinct(StringComparer.Ordinal))
            AddInvalidation(ids.Invalidation(user), "user:" + user, user == value.AssignedTechnicianId ? value.Id : null, operation);
        if (oldStatus == EventStatus.New || value.Status == EventStatus.New)
            AddInvalidation(ids.AvailableInvalidationId, "technicians-available", null, operation);
    }

    private void AddInvalidation(Guid id, string audience, Guid? eventId, Guid operationId) => database.OutboxMessages.Add(new()
    {
        Id = id,
        WorkKind = OutboxWorkKind.LiveInvalidation,
        Audience = audience,
        OperationId = operationId,
        PayloadJson = JsonSerializer.Serialize(new EventInvalidation(operationId, eventId, InvalidationKind.EventChanged)),
        NextAttemptAtUtc = clock.GetUtcNow()
    });
}
