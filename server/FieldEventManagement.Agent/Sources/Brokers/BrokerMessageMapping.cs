using System.Text.Json;
using FieldEventManagement.Contracts;
using FluentValidation;

namespace FieldEventManagement.Agent.Sources.Brokers;

// Mapping only: no broker connection, subscription, acknowledgement or hosted listener.
public static class BrokerMessageMapping
{
    public static EventPayload Map(ReadOnlySpan<byte> body, string authenticatedSourceId)
    {
        var payload = JsonSerializer.Deserialize<EventPayload>(body, CanonicalPayload.JsonOptions)
            ?? throw new JsonException("A broker event payload is required.");
        payload = payload with { SourceId = authenticatedSourceId };
        new EventPayloadValidator().ValidateAndThrow(payload);
        return payload;
    }
}
