using System.Globalization;
using FieldEventManagement.Contracts.Grpc;
using FluentValidation;

namespace FieldEventManagement.Contracts;

public static class ProtobufEventMapping
{
    public const string ReceiptTimestampFormat = "O";
    private static readonly string[] ReceiptTimestampFormats = [ReceiptTimestampFormat, CanonicalPayload.TimestampFormat];
    public static EventReceipt ToProtobufReceipt(BackendReceipt receipt) => new()
    {
        EventId = receipt.EventId.ToString(),
        AcceptedMessageId = receipt.AcceptedMessageId.ToString(),
        PersistedAtUtc = receipt.PersistedAtUtc.ToUniversalTime().ToString(ReceiptTimestampFormat, CultureInfo.InvariantCulture),
        Disposition = receipt.GetDisposition() switch
        {
            IngestionReceiptDisposition.Created => ReceiptDisposition.Created,
            IngestionReceiptDisposition.AlreadyAccepted => ReceiptDisposition.AlreadyAccepted,
            _ => throw new ArgumentException("Receipt has an unknown disposition.", nameof(receipt))
        }
    };
    public static EventEnvelope ToProtobuf(DeliveryEnvelope envelope)
    {
        var value = envelope.Payload;
        new EventPayloadValidator().ValidateAndThrow(value);
        var result = new EventEnvelope
        {
            MessageId = envelope.MessageId.ToString(),
            SourceId = value.SourceId,
            ExternalEventId = value.ExternalEventId,
            Type = value.Type,
            Title = value.Title,
            Priority = (Priority)(int)value.Priority,
            SchemaVersion = value.SchemaVersion,
            OccurredAtUtc = value.OccurredAtUtc
        };
        if (value.Description is not null) result.Description = value.Description;
        if (value.LocationLabel is not null) result.LocationLabel = value.LocationLabel;
        MapCoordinates(value, result);
        return result;
    }

    private static void MapCoordinates(EventPayload value, EventEnvelope result)
    {
        if (value.Latitude is { } latitude) result.LatitudeMicrodegrees = checked((long)(latitude * CanonicalPayload.Microdegrees));
        if (value.Longitude is { } longitude) result.LongitudeMicrodegrees = checked((long)(longitude * CanonicalPayload.Microdegrees));
    }

    public static EventPayload ToPayload(EventEnvelope value) => new()
    {
        SchemaVersion = value.SchemaVersion,
        SourceId = value.SourceId,
        ExternalEventId = value.ExternalEventId,
        Type = value.Type,
        Title = value.Title,
        Description = value.HasDescription ? value.Description : null,
        LocationLabel = value.HasLocationLabel ? value.LocationLabel : null,
        Latitude = value.HasLatitudeMicrodegrees ? value.LatitudeMicrodegrees / CanonicalPayload.Microdegrees : null,
        Longitude = value.HasLongitudeMicrodegrees ? value.LongitudeMicrodegrees / CanonicalPayload.Microdegrees : null,
        Priority = (EventPriority)(int)value.Priority,
        OccurredAtUtc = value.OccurredAtUtc
    };

    public static bool IsValidReceipt(EventReceipt receipt, Guid messageId) =>
        MatchesReceiptIds(receipt, messageId)
        && DateTimeOffset.TryParseExact(receipt.PersistedAtUtc, ReceiptTimestampFormats,
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)
        && receipt.Disposition is ReceiptDisposition.Created or ReceiptDisposition.AlreadyAccepted;

    private static bool MatchesReceiptIds(EventReceipt receipt, Guid messageId) =>
        Guid.TryParse(receipt.AcceptedMessageId, out var accepted) && accepted == messageId
        && Guid.TryParse(receipt.EventId, out var eventId) && eventId != Guid.Empty;
}
