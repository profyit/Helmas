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

    /// <summary>Records a mutation: actor identity, timestamp and history id come from the mutation.</summary>
    internal static EventHistory Create(FieldEvent value, EventMutation mutation, EventChange change)
    {
        var now = mutation.Clock.GetUtcNow().ToUniversalTime();
        return new()
        {
            Id = mutation.HistoryId ?? Guid.CreateVersion7(now),
            EventId = value.Id,
            Action = change.Action,
            OldStatus = change.OldStatus,
            NewStatus = value.Status,
            OldTechnicianId = change.OldAssignee,
            NewTechnicianId = value.AssignedTechnicianId,
            OldPriority = change.OldPriority,
            NewPriority = value.Priority,
            ActorType = AuditActorType.Human,
            ActorId = mutation.Actor.UserId,
            CreatedAtUtc = now,
            Reason = change.Reason
        };
    }

    /// <summary>Records the machine-stamped entry written when the event is created.</summary>
    internal static EventHistory Creation(FieldEvent value, EventOrigin origin, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EventId = value.Id,
        Action = EventAction.Created,
        NewStatus = value.Status,
        NewTechnicianId = value.AssignedTechnicianId,
        NewPriority = value.Priority,
        ActorType = AuditActorType.Machine,
        ActorId = origin.MachineActorId,
        CreatedAtUtc = now
    };
}
