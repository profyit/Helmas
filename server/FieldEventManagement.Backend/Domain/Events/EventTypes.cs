namespace FieldEventManagement.Backend.Domain.Events;

public enum EventStatus { New = 1, Assigned = 2, InProgress = 3, Waiting = 4, Closed = 5, Cancelled = 6 }
public enum EventTrigger { Assign = 1, Start = 2, Wait = 3, Resume = 4, Close = 5, Cancel = 6 }
public enum EventPriority { Low = 1, Normal = 2, High = 3, Critical = 4 }
public enum ActorRole { Dispatcher = 1, Technician = 2 }
public enum AuditActorType { Machine = 1, Human = 2 }
public enum EventAction { Created = 1, Assign = 2, Reassign = 3, Start = 4, Wait = 5, Resume = 6, Close = 7, Cancel = 8, ChangePriority = 9, AddComment = 10, RequestCreated = 11, RequestApproved = 12, RequestRejected = 13, RequestWithdrawn = 14 }

// Query vocabulary only: mirrors EventStatus for concrete states and adds the
// Active pseudo-state that excludes terminal states. It is never persisted.
public enum EventStatusFilter { New = 1, Assigned = 2, InProgress = 3, Waiting = 4, Closed = 5, Cancelled = 6, Active = 7 }
public enum EventSort { ReceivedAtUtc = 1, UpdatedAtUtc = 2, Priority = 3, Title = 4, Status = 5 }

public enum EventCommandKind { Assign = 1, Reassign = 2, Transition = 3, ChangePriority = 4, AddComment = 5, CreateRequest = 6, ApproveRequest = 7, RejectRequest = 8, WithdrawRequest = 9 }
public enum CommandResultCode { Completed = 1 }

public sealed record EventActor(string UserId, ActorRole Role, bool IsEnabled);
public sealed record EventOrigin(Guid MessageId, string SourceId, string ExternalEventId, string PayloadHash, string MachineActorId);
public sealed record EventDetails(string Type, string Title, string? Description, string? LocationLabel,
    decimal? Latitude, decimal? Longitude, EventPriority Priority, DateTimeOffset OccurredAtUtc);

/// <summary>
/// The shared inputs of one domain mutation: who performs it, when it runs and
/// which history entry records it. Built once per command and reused by every
/// <see cref="FieldEvent"/> method it drives.
/// </summary>
public sealed record EventMutation(EventActor Actor, TimeProvider Clock, Guid? HistoryId = null);

/// <summary>What a history entry records: the action plus the state it replaced.</summary>
public sealed record EventChange(EventAction Action, EventStatus? OldStatus, string? OldAssignee,
    EventPriority? OldPriority, string? Reason = null);

public static class EventLimits
{
    public const int RowVersionBytes = 8;
    public const int UserId = 128;
    public const int Comment = 2000;
    public const int Reason = 500;
}
