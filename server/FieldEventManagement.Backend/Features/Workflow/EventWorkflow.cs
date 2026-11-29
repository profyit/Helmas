using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class EventWorkflow(AppDbContext database, TimeProvider clock)
{
    public async Task<Guid?> ApplyAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var value = context.Value;
        var ids = context.Ids;
        var actor = context.Request.Actor;
        var command = context.Request.Command;
        var mutation = new EventMutation(actor, clock, ids.HistoryId);
        switch (command.Kind)
        {
            case EventCommandKind.Assign:
            case EventCommandKind.Reassign:
                var enabled = await IsTechnicianAsync(command.TechnicianId!, cancellationToken);
                if (command.Kind == EventCommandKind.Assign) ApplyDomain(() => value.Assign(mutation, command.TechnicianId!, enabled));
                else ApplyDomain(() => value.Reassign(mutation, command.TechnicianId!, enabled, command.Text));
                break;
            case EventCommandKind.Transition:
                ApplyDomain(() => value.Transition(mutation, command.Trigger!.Value, command.Text));
                break;
            case EventCommandKind.ChangePriority:
                ApplyDomain(() => value.ChangePriority(mutation, command.Priority!.Value));
                break;
            case EventCommandKind.AddComment:
                Guid? comment = null;
                ApplyDomain(() => comment = value.AddComment(mutation, command.Text!, ids.CommentId).Id);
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
         where user.Id == userId && user.IsEnabled && role.NormalizedName == IdentityRoles.Normalized.Technician
         select user).AnyAsync(cancellationToken);
}
