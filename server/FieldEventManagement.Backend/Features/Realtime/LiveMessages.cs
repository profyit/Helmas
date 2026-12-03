using System.Text.Json;
using System.Text.Json.Serialization;
using FieldEventManagement.Backend.Persistence.Entities;

namespace FieldEventManagement.Backend.Features.Realtime;

/// <summary>The SignalR client contract and the live messages carried over it.</summary>
public interface IEventClient
{
    Task PresenceChanged();
    Task EventInvalidated(EventInvalidation message);
    Task NotificationReceived(NotificationMessage message);
}

[JsonConverter(typeof(InvalidationKindConverter))]
public enum InvalidationKind { EventCreated = 1, EventChanged = 2, AvailableEventsChanged = 3 }

// Outbox payloads written before invalidations carried the numeric enum still hold
// the legacy name; read both so queued rows are not lost when the column changes.
public sealed class InvalidationKindConverter : JsonConverter<InvalidationKind>
{
    public override InvalidationKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => (InvalidationKind)reader.GetInt32(),
            JsonTokenType.String when Enum.TryParse<InvalidationKind>(reader.GetString(), out var kind) => kind,
            _ => throw new JsonException("Unknown invalidation kind.")
        };
    public override void Write(Utf8JsonWriter writer, InvalidationKind value, JsonSerializerOptions options) =>
        writer.WriteNumberValue((int)value);
}

public sealed record EventInvalidation(Guid OperationId, Guid? EventId, InvalidationKind Kind);
public sealed record NotificationMessage(Guid Id, Guid? EventId, NotificationKind Kind, string Title, string Message, DateTimeOffset CreatedAtUtc);
