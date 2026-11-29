namespace FieldEventManagement.Backend.Domain.Events;

public enum EventStatus { New = 1, Assigned, InProgress, Waiting, Closed, Cancelled }
public enum EventTrigger { Assign = 1, Start, Wait, Resume, Close, Cancel }
public enum EventPriority { Low = 1, Normal, High, Critical }
public enum ActorRole { Dispatcher = 1, Technician }
public enum AuditActorType { Machine = 1, Human }
public enum EventAction { Created = 1, Assign, Reassign, Start, Wait, Resume, Close, Cancel, ChangePriority, AddComment, RequestCreated, RequestApproved, RequestRejected, RequestWithdrawn }

// Query vocabulary only: mirrors EventStatus for concrete states and adds the
// Active pseudo-state that excludes terminal states. It is never persisted.
public enum EventStatusFilter { New = 1, Assigned, InProgress, Waiting, Closed, Cancelled, Active }
public enum EventSort { ReceivedAtUtc = 1, UpdatedAtUtc, Priority, Title, Status }

public enum EventCommandKind { Assign = 1, Reassign, Transition, ChangePriority, AddComment, CreateRequest, ApproveRequest, RejectRequest, WithdrawRequest }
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
    public const int UserId = 128;
    public const int Comment = 2000;
    public const int Reason = 500;
}
