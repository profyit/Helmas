namespace FieldEventManagement.Contracts;

public enum EventPriority { Low = 1, Normal = 2, High = 3, Critical = 4 }

public record SourceEventRequest
{
    public int SchemaVersion { get; init; }
    public string ExternalEventId { get; init; } = "";
    public string Type { get; init; } = "";
    public string Title { get; init; } = "";
    public string? Description { get; init; }
    public string? LocationLabel { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public EventPriority Priority { get; init; }
    public string OccurredAtUtc { get; init; } = "";
}

public sealed record EventPayload : SourceEventRequest
{
    public string SourceId { get; init; } = "";
}

public sealed record DeliveryEnvelope(Guid MessageId, EventPayload Payload, string PayloadHash);
public sealed record SourceReceipt(Guid MessageId, DateTimeOffset AcceptedAtUtc);
public sealed record BackendReceipt(Guid EventId, Guid AcceptedMessageId, DateTimeOffset PersistedAtUtc, string Disposition);
