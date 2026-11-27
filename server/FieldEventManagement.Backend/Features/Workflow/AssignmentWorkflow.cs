using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class AssignmentWorkflow(AppDbContext database, EventWorkflow events, TimeProvider clock)
{
    public async Task<Guid> ApplyAsync(FieldEvent value, EventActor actor, EventCommand command, CommandIdentifiers ids, CancellationToken cancellationToken)
    {
        if (command.Kind == EventCommandKind.CreateRequest)
        {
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
            value.RecordRequest(actor, EventAction.RequestCreated, clock, ids.HistoryId);
            return ids.RequestId;
        }
        var request = await database.AssignmentRequests.SingleOrDefaultAsync(request => request.Id == command.RequestId
            && request.EventId == value.Id, cancellationToken) ?? throw new WorkflowConflictException("Request unavailable.");
        if (command.Kind == EventCommandKind.WithdrawRequest)
        {
            if (actor.Role != ActorRole.Technician || request.TechnicianId != actor.UserId)
                throw new UnauthorizedAccessException("Only the requester can withdraw.");
        }
        else if (actor.Role != ActorRole.Dispatcher) throw new UnauthorizedAccessException("Dispatcher required.");
        if (request.Status != AssignmentRequestStatus.Pending || Convert.ToBase64String(request.RowVersion) != command.RequestVersion)
            throw new WorkflowConflictException("Request changed. Refresh before trying again.");
        RequireAvailable(value);
        if (command.Kind == EventCommandKind.ApproveRequest)
        {
            var enabled = await events.IsTechnicianAsync(request.TechnicianId, cancellationToken);
            EventWorkflow.ApplyDomain(() => value.Assign(actor, request.TechnicianId, enabled, clock, ids.HistoryId));
            value.RecordRequest(actor, EventAction.RequestApproved, clock, ids.RequestHistoryId);
            Decide(request, AssignmentRequestStatus.Approved, actor.UserId);
        }
        else
        {
            Decide(request, command.Kind == EventCommandKind.WithdrawRequest ? AssignmentRequestStatus.Withdrawn : AssignmentRequestStatus.Rejected, actor.UserId);
            value.RecordRequest(actor, command.Kind == EventCommandKind.WithdrawRequest ? EventAction.RequestWithdrawn : EventAction.RequestRejected, clock, ids.HistoryId);
        }
        return request.Id;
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
