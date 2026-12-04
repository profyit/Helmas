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
public enum IngestionReceiptDisposition { Created = 1, AlreadyAccepted = 2 }

/// <summary>The existing REST receipt retains its published string tokens at this transport boundary.</summary>
public sealed record BackendReceipt(Guid EventId, Guid AcceptedMessageId, DateTimeOffset PersistedAtUtc, string Disposition)
{
    private const string CreatedCode = "created";
    private const string AlreadyAcceptedCode = "alreadyAccepted";
    public static BackendReceipt Create(Guid eventId, Guid messageId, DateTimeOffset persistedAtUtc, IngestionReceiptDisposition disposition) =>
        new(eventId, messageId, persistedAtUtc, disposition switch
        {
            IngestionReceiptDisposition.Created => CreatedCode,
            IngestionReceiptDisposition.AlreadyAccepted => AlreadyAcceptedCode,
            _ => throw new ArgumentOutOfRangeException(nameof(disposition))
        });

    public IngestionReceiptDisposition? GetDisposition() => Disposition switch
    {
        CreatedCode => IngestionReceiptDisposition.Created,
        AlreadyAcceptedCode => IngestionReceiptDisposition.AlreadyAccepted,
        _ => null
    };
}
