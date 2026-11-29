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
        var value = context.Value;
        var ids = context.Ids;
        var actor = context.Request.Actor;
        var command = context.Request.Command;
        var dispatchers = await (from user in database.Users
                                 join membership in database.UserRoles on user.Id equals membership.UserId
                                 join role in database.Roles on membership.RoleId equals role.Id
                                 where user.IsEnabled && role.NormalizedName == IdentityRoles.Normalized.Dispatcher
                                 select user.Id).Distinct().ToArrayAsync(cancellationToken);
        var notices = new HashSet<(string User, NotificationKind Kind)>();
        if (oldTechnician != value.AssignedTechnicianId)
        {
            if (oldTechnician is not null) notices.Add((oldTechnician, NotificationKind.EventRemoved));
            if (value.AssignedTechnicianId is { } assigned) notices.Add((assigned, NotificationKind.AssignmentChanged));
        }
        else if (actor.Role == ActorRole.Technician && command.Kind is EventCommandKind.Transition or EventCommandKind.AddComment or EventCommandKind.CreateRequest)
        {
            var kind = command.Kind == EventCommandKind.AddComment ? NotificationKind.CommentAdded
                : command.Kind == EventCommandKind.CreateRequest ? NotificationKind.AssignmentRequested : NotificationKind.StatusChanged;
            foreach (var dispatcher in dispatchers) notices.Add((dispatcher, kind));
        }
        else if (actor.Role == ActorRole.Dispatcher && value.AssignedTechnicianId is { } technician
            && command.Kind is EventCommandKind.Transition or EventCommandKind.ChangePriority or EventCommandKind.AddComment)
            notices.Add((technician, command.Kind == EventCommandKind.AddComment ? NotificationKind.CommentAdded
                : command.Kind == EventCommandKind.ChangePriority ? NotificationKind.PriorityChanged : NotificationKind.StatusChanged));
        foreach (var entry in database.ChangeTracker.Entries<AssignmentRequest>().Where(entry => entry.State == EntityState.Modified))
            if (entry.Entity.Status is AssignmentRequestStatus.Approved or AssignmentRequestStatus.Rejected)
                notices.Add((entry.Entity.TechnicianId, NotificationKind.RequestDecided));
        foreach (var (user, kind) in notices.Where(notice => notice.User != actor.UserId))
        {
            var identifier = ids.Notification(user, kind);
            var notification = new UserNotification
            {
                Id = identifier.Notification,
                UserId = user,
                EventId = kind == NotificationKind.EventRemoved ? null : value.Id,
                Kind = kind,
                OperationId = command.OperationId,
                CommandReceiptId = ids.ReceiptId,
                Title = "Field event update",
                Message = kind == NotificationKind.EventRemoved ? "An event is no longer assigned to you." : $"Field event update: {kind}.",
                CreatedAtUtc = clock.GetUtcNow()
            };
            database.UserNotifications.Add(notification);
            database.OutboxMessages.Add(new()
            {
                Id = identifier.Outbox,
                WorkKind = OutboxWorkKind.NotificationDelivery,
                NotificationId = notification.Id,
                OperationId = command.OperationId,
                NextAttemptAtUtc = clock.GetUtcNow()
            });
        }
        AddInvalidation(ids.DispatcherInvalidationId, "dispatchers", value.Id, command.OperationId);
        foreach (var user in new[] { oldTechnician, value.AssignedTechnicianId }.OfType<string>().Distinct(StringComparer.Ordinal))
            AddInvalidation(ids.Invalidation(user), "user:" + user, user == value.AssignedTechnicianId ? value.Id : null, command.OperationId);
        if (oldStatus == EventStatus.New || value.Status == EventStatus.New)
            AddInvalidation(ids.AvailableInvalidationId, "technicians-available", null, command.OperationId);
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
