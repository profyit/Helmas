namespace FieldEventManagement.Backend.Features.Events;

public sealed record EventSummary(Guid Id, string Title, string Type, string Priority, string Status,
    DateTimeOffset OccurredAtUtc, DateTimeOffset ReceivedAtUtc, DateTimeOffset UpdatedAtUtc, string Version);
public sealed record EventPage(EventSummary[] Items, int Skip, int Take, long Total);
public sealed record EventDetail(EventSummary Event, string SourceId, string ExternalEventId,
    string? Description, string? LocationLabel, decimal? Latitude, decimal? Longitude);
public sealed record HistoryEntry(Guid Id, string Action, string? OldStatus, string NewStatus,
    string ActorType, string ActorId, DateTimeOffset CreatedAtUtc);
public sealed record HistoryPage(HistoryEntry[] Items, int Skip, int Take, long Total);
public sealed record InboxItem(Guid Id, Guid? EventId, string Kind, string Title, string Message, DateTimeOffset CreatedAtUtc);
public sealed record InboxPage(InboxItem[] Items, int Skip, int Take, long Total);
