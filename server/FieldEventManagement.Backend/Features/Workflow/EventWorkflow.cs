using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class EventWorkflow(AppDbContext database, TimeProvider clock)
{
    public async Task<Guid?> ApplyAsync(FieldEvent value, EventActor actor, EventCommand command, CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        switch (command.Kind)
        {
            case EventCommandKind.Assign:
            case EventCommandKind.Reassign:
                var enabled = await IsTechnicianAsync(command.TechnicianId!, cancellationToken);
                if (command.Kind == EventCommandKind.Assign) ApplyDomain(() => value.Assign(actor, command.TechnicianId!, enabled, clock, ids.HistoryId));
                else ApplyDomain(() => value.Reassign(actor, command.TechnicianId!, enabled, clock, command.Text, ids.HistoryId));
                break;
            case EventCommandKind.Transition:
                ApplyDomain(() => value.Transition(actor, Enum.Parse<EventTrigger>(command.Trigger!), clock, command.Text, ids.HistoryId));
                break;
            case EventCommandKind.ChangePriority:
                ApplyDomain(() => value.ChangePriority(actor, Enum.Parse<EventPriority>(command.Priority!), clock, ids.HistoryId));
                break;
            case EventCommandKind.AddComment:
                Guid? comment = null;
                ApplyDomain(() => comment = value.AddComment(actor, command.Text!, clock, ids.HistoryId, ids.CommentId).Id);
                return comment;
            default: throw new InvalidOperationException("Unsupported event workflow command.");
        }
        return null;
    }
    internal static void ApplyDomain(Action action)
    {
        try { action(); }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        { throw new WorkflowConflictException("The event rules rejected this action.", exception); }
    }
    public Task<bool> IsTechnicianAsync(string userId, CancellationToken cancellationToken) =>
        (from user in database.Users
         join membership in database.UserRoles on user.Id equals membership.UserId
         join role in database.Roles on membership.RoleId equals role.Id
         where user.Id == userId && user.IsEnabled && role.NormalizedName == "TECHNICIAN"
         select user).AnyAsync(cancellationToken);
}
