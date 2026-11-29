using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence.Entities;

namespace FieldEventManagement.Backend.Features.Events;

public sealed record EventSummary(Guid Id, string Title, string Type, EventPriority Priority, EventStatus Status,
    DateTimeOffset OccurredAtUtc, DateTimeOffset ReceivedAtUtc, DateTimeOffset UpdatedAtUtc, string Version,
    string? AssignedTechnicianId = null, EventAction[]? AllowedActions = null);
public sealed record EventPage(EventSummary[] Items, int Skip, int Take, long Total);
public sealed record EventDetail(EventSummary Event, string SourceId, string ExternalEventId,
    string? Description, string? LocationLabel, decimal? Latitude, decimal? Longitude);
public sealed record HistoryEntry(Guid Id, EventAction Action, EventStatus? OldStatus, EventStatus NewStatus,
    AuditActorType ActorType, string ActorId, DateTimeOffset CreatedAtUtc, string? OldTechnicianId = null,
    string? NewTechnicianId = null, EventPriority? OldPriority = null, EventPriority? NewPriority = null, string? Reason = null, string? ActorName = null);
public sealed record HistoryPage(HistoryEntry[] Items, int Skip, int Take, long Total);
public sealed record InboxItem(Guid Id, Guid? EventId, NotificationKind Kind, string Title, string Message, DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc = null, DateTimeOffset? AcknowledgedAtUtc = null, bool AcknowledgementEligible = false);
public sealed record InboxPage(InboxItem[] Items, int Skip, int Take, long Total);
public sealed record AvailableEvent(Guid Id, string Title, string Type, EventPriority Priority, string Version, EventAction[] AllowedActions);
public sealed record AvailablePage(AvailableEvent[] Items, int Skip, int Take, long Total);
public sealed record TechnicianSummary(string Id, string Name, long ActiveWorkload, bool Online);
public sealed record TechnicianPage(TechnicianSummary[] Items, int Skip, int Take, long Total);
public sealed record RequestSummary(Guid Id, Guid EventId, string EventTitle, string TechnicianId, string TechnicianName,
    AssignmentRequestStatus Status, DateTimeOffset RequestedAtUtc, DateTimeOffset? DecidedAtUtc, string Version, string EventVersion, EventAction[] AllowedActions);
public sealed record RequestPage(RequestSummary[] Items, int Skip, int Take, long Total);
public sealed record CommentSummary(Guid Id, string AuthorUserId, string Text, DateTimeOffset CreatedAtUtc, string AuthorName);
public sealed record CommentPage(CommentSummary[] Items, int Skip, int Take, long Total);
public sealed record SummaryCounts(long Total, long Active, long New, long Assigned, long InProgress, long Waiting,
    long Closed, long Cancelled, long Low, long Normal, long High, long Critical, DateTimeOffset AsOfUtc);
public sealed record EventQuery(int? Skip = null, int? Take = null, EventStatusFilter? Status = null, EventPriority? Priority = null,
    string? Type = null, string? TechnicianId = null, string? Search = null, EventSort? Sort = null, bool Descending = true);
