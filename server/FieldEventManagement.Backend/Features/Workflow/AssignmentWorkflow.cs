using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class AssignmentWorkflow(AppDbContext database, EventWorkflow events, TimeProvider clock)
{
    public async Task<Guid> ApplyAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var value = context.Value;
        var actor = context.Request.Actor;
        var command = context.Request.Command;
        if (command.Kind == EventCommandKind.CreateRequest) return await CreateAsync(context, cancellationToken);
        var request = await database.AssignmentRequests.SingleOrDefaultAsync(request => request.Id == command.RequestId
            && request.EventId == value.Id, cancellationToken) ?? throw new WorkflowConflictException("Request unavailable.");
        RequireDecisionActor(actor, command.Kind, request.TechnicianId);
        if (request.Status != AssignmentRequestStatus.Pending || Convert.ToBase64String(request.RowVersion) != command.RequestVersion)
            throw new WorkflowConflictException("Request changed. Refresh before trying again.");
        RequireAvailable(value);
        return await ApplyDecisionAsync(context, request, cancellationToken);
    }

    private async Task<Guid> ApplyDecisionAsync(CommandContext context, AssignmentRequest request, CancellationToken cancellationToken)
    {
        var value = context.Value;
        var ids = context.Ids;
        var actor = context.Request.Actor;
        var command = context.Request.Command;
        var mutation = new EventMutation(actor, clock, ids.HistoryId);
        if (command.Kind == EventCommandKind.ApproveRequest)
        {
            var enabled = await events.IsTechnicianAsync(request.TechnicianId, cancellationToken);
            EventWorkflow.ApplyDomain(() => value.Assign(mutation, request.TechnicianId, enabled));
            value.RecordRequest(mutation with { HistoryId = ids.RequestHistoryId }, EventAction.RequestApproved);
            Decide(request, AssignmentRequestStatus.Approved, actor.UserId);
        }
        else
        {
            Decide(request, command.Kind == EventCommandKind.WithdrawRequest ? AssignmentRequestStatus.Withdrawn : AssignmentRequestStatus.Rejected, actor.UserId);
            value.RecordRequest(mutation, command.Kind == EventCommandKind.WithdrawRequest ? EventAction.RequestWithdrawn : EventAction.RequestRejected);
        }
        return request.Id;
    }

    private async Task<Guid> CreateAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var value = context.Value;
        var ids = context.Ids;
        var actor = context.Request.Actor;
        var mutation = new EventMutation(actor, clock, ids.HistoryId);
        if (actor.Role != ActorRole.Technician) throw new UnauthorizedAccessException("Only technicians request assignment.");
        RequireAvailable(value);
        if (await database.AssignmentRequests.AnyAsync(request => request.EventId == value.Id
            && request.TechnicianId == actor.UserId && request.Status == AssignmentRequestStatus.Pending, cancellationToken))
            throw new WorkflowConflictException("A pending request already exists.");
        database.AssignmentRequests.Add(new()
        {
            Id = ids.RequestId,
            EventId = value.Id,
            TechnicianId = actor.UserId,
            RequestedAtUtc = clock.GetUtcNow()
        });
        value.RecordRequest(mutation, EventAction.RequestCreated);
        return ids.RequestId;
    }

    private static void RequireDecisionActor(EventActor actor, EventCommandKind kind, string technicianId)
    {
        if (kind == EventCommandKind.WithdrawRequest)
        {
            if (actor.Role != ActorRole.Technician || technicianId != actor.UserId)
                throw new UnauthorizedAccessException("Only the requester can withdraw.");
        }
        else if (actor.Role != ActorRole.Dispatcher) throw new UnauthorizedAccessException("Dispatcher required.");
    }

    public async Task ResolvePendingAsync(FieldEvent value, string actor, CancellationToken cancellationToken)
    {
        if (value.Status == EventStatus.New) return;
        foreach (var request in await database.AssignmentRequests.Where(request => request.EventId == value.Id
            && request.Status == AssignmentRequestStatus.Pending).ToListAsync(cancellationToken))
            if (request.Status == AssignmentRequestStatus.Pending) Decide(request, AssignmentRequestStatus.Rejected, actor);
    }
    private void Decide(AssignmentRequest request, AssignmentRequestStatus status, string actor)
    { request.Status = status; request.DecidedAtUtc = clock.GetUtcNow(); request.DecidedByUserId = actor; }
    private static void RequireAvailable(FieldEvent value)
    {
        if (value.Status != EventStatus.New || value.AssignedTechnicianId is not null)
            throw new WorkflowConflictException("Only an unassigned New event permits requests.");
    }
}
