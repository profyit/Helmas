namespace FieldEventManagement.Backend.Domain.Events;

public sealed class EventHistory
{
    private EventHistory() { }
    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public EventAction Action { get; private set; }
    public EventStatus? OldStatus { get; private set; }
    public EventStatus NewStatus { get; private set; }
    public string? OldTechnicianId { get; private set; }
    public string? NewTechnicianId { get; private set; }
    public EventPriority? OldPriority { get; private set; }
    public EventPriority NewPriority { get; private set; }
    public AuditActorType ActorType { get; private set; }
    public string ActorId { get; private set; } = "";
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public string? Reason { get; private set; }

    internal static EventHistory Create(FieldEvent value, EventAction action, EventStatus? oldStatus,
        string? oldAssignee, EventPriority? oldPriority, AuditActorType actorType, string actorId, DateTimeOffset now, string? reason, Guid? id = null) => new()
        {
            Id = id ?? Guid.CreateVersion7(now),
            EventId = value.Id,
            Action = action,
            OldStatus = oldStatus,
            NewStatus = value.Status,
            OldTechnicianId = oldAssignee,
            NewTechnicianId = value.AssignedTechnicianId,
            OldPriority = oldPriority,
            NewPriority = value.Priority,
            ActorType = actorType,
            ActorId = actorId,
            CreatedAtUtc = now,
            Reason = reason
        };
}
